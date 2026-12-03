using System.Collections.Generic;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class PlayerInventory : MonoBehaviour
{
    [Header("Controls")]
    public Key useActiveKey = Key.E;

    [Header("Sounds")]
    [Tooltip("Seconds a 'use sound' prefab lives before it is removed (longer than the longest sound)")]
    public float useSoundLifetime = 5f;

    [Header("Owned items (read only)")]
    public List<ItemData> passives = new List<ItemData>();
    public ItemData activeItem;

    PlayerStats stats;
    ThirdPersonController controller;
    int bonusMaxHealth;
    int floorDamageBonus; // Syringe: lasts until the next floor
    bool startFullHealth; // set for the first floor of a new run
    readonly List<GameObject> spawnedCompanions = new List<GameObject>();

    // Each active item keeps its own cooldown, so swapping items can't be used to skip it
    readonly Dictionary<ItemData, float> activeReadyTimes = new Dictionary<ItemData, float>();

    float ReadyTimeOf(ItemData item)
    {
        return item != null && activeReadyTimes.TryGetValue(item, out float t) ? t : 0f;
    }

    // Used by the HUD
    public float ActiveCooldownLeft => activeItem == null ? 0f : Mathf.Max(0f, ReadyTimeOf(activeItem) - Time.time);
    public float ActiveCooldownTotal => activeItem == null ? 0f : activeItem.cooldown;
    public bool ActiveReady => activeItem != null && ActiveCooldownLeft <= 0f;

    public bool Has(ItemData item) => passives.Contains(item) || activeItem == item;

    // A brand new run: the first floor starts with full health (maximum included)
    public void StartRunWithFullHealth()
    {
        startFullHealth = true;
    }

    // Permanent shop upgrade: raises the maximum HP of every floor of the run
    public void AddMaxHealthBonus(int amount)
    {
        bonusMaxHealth += amount;
    }

    // A new floor's player takes over from the previous one: same items, same cooldowns
    public void CopyFrom(PlayerInventory other)
    {
        passives = new List<ItemData>(other.passives);
        activeItem = other.activeItem;
        bonusMaxHealth = other.bonusMaxHealth;
        floorDamageBonus = other.floorDamageBonus;

        activeReadyTimes.Clear();
        foreach (KeyValuePair<ItemData, float> pair in other.activeReadyTimes)
            activeReadyTimes[pair.Key] = pair.Value;
    }

    void Awake()
    {
        stats = GetComponentInChildren<PlayerStats>(true);
        controller = GetComponentInChildren<ThirdPersonController>(true);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // New floor: the Syringe's damage bonus ends
        if (floorDamageBonus != 0 && stats != null)
        {
            stats.damage = Mathf.Max(1, stats.damage - floorDamageBonus);
            floorDamageBonus = 0;
        }

        // Each floor has its own Health: give it the max HP earned so far
        Health health = FindAnyObjectByType<Health>();
        if (health != null)
        {
            if (bonusMaxHealth != 0) health.maximum += bonusMaxHealth;

            // A new run starts with full health (both ways Health can start: from its own
            // Start Value, or from the HP variable that follows the player between floors)
            if (startFullHealth)
            {
                health.startValue = health.maximum;
                if (health.variable != null) health.variable.RuntimeValue = health.maximum;
                startFullHealth = false;
            }
        }
    }

    void Update()
    {
        if (activeItem == null || Keyboard.current == null) return;

        if (Keyboard.current[useActiveKey].wasPressedThisFrame && ActiveReady)
            UseActive();
    }

    /// <summary>
    /// Gives an item to the player. For an active item, it returns the active item that was
    /// replaced (null if the player held none), so the pickup can swap with it.
    /// </summary>
    public ItemData Acquire(ItemData item)
    {
        if (item == null) return null;

        // Name and description appear on screen
        ItemPopup.Show(item);

        if (item.type == ItemType.Passive)
        {
            passives.Add(item);
            ApplyPassive(item);
            return null;
        }

        // Active item: it takes the place of the one in hand
        ItemData previous = activeItem;
        activeItem = item;
        return previous;
    }

    // --- Passive items ---

    void ApplyPassive(ItemData item)
    {
        if (stats != null)
        {
            stats.damage      = Mathf.Max(1,    stats.damage + item.damageBonus);
            stats.fireRate    = Mathf.Max(0.5f, stats.fireRate + item.fireRateBonus);
            stats.bulletSpeed = Mathf.Max(3f,   stats.bulletSpeed + item.bulletSpeedBonus);
            stats.bulletSize  = Mathf.Max(0.1f, stats.bulletSize + item.bulletSizeBonus);
            stats.range       = Mathf.Max(3f,   stats.range + item.rangeBonus);
            stats.bulletsPerShot = Mathf.Max(1, stats.bulletsPerShot + item.extraBulletsBonus);
            stats.poisonDamage   = Mathf.Max(0, stats.poisonDamage + item.poisonBonus);
        }

        if (controller != null && item.moveSpeedBonus != 0f)
        {
            controller.MoveSpeed   = Mathf.Max(1f, controller.MoveSpeed + item.moveSpeedBonus);
            controller.SprintSpeed = Mathf.Max(1f, controller.SprintSpeed + item.moveSpeedBonus);
        }

        // Picked up a companion: it shows up on Cloche right away
        if (item.companionPrefab != null) RespawnCompanions();

        Health health = FindAnyObjectByType<Health>();
        if (health == null) return;

        if (item.maxHealthBonus != 0)
        {
            health.maximum += item.maxHealthBonus;
            bonusMaxHealth += item.maxHealthBonus;
            if (item.maxHealthBonus > 0) health.Add(item.maxHealthBonus);
        }

        if (item.healOnPickup > 0) health.Add(item.healOnPickup);
    }

    // --- Companions (Junior) ---

    // Called by every RoomController when the player enters a room:
    // old companions are removed, new ones appear on Cloche.
    public void RespawnCompanions()
    {
        foreach (GameObject companion in spawnedCompanions)
            if (companion != null) Destroy(companion);
        spawnedCompanions.Clear();

        Vector3 spawnPosition = PlayerBody.position;

        foreach (ItemData item in passives)
        {
            if (item.companionPrefab == null) continue;
            spawnedCompanions.Add(Instantiate(item.companionPrefab, spawnPosition, Quaternion.identity));
        }
    }

    // --- Active item ---

    void UseActive()
    {
        bool used = false;

        switch (activeItem.activeEffect)
        {
            case ActiveEffect.Heal:          used = DoHeal();         break;
            case ActiveEffect.Blast:         used = DoBlast();        break;
            case ActiveEffect.Gear:          used = DoGear();         break;
            case ActiveEffect.AreaDamage:    used = DoAreaDamage();   break;
            case ActiveEffect.FreezeEnemies: used = DoFreeze();       break;
            case ActiveEffect.Syringe:       used = DoSyringe();      break;
        }

        // If it couldn't be used, the cooldown doesn't start
        if (used)
        {
            activeReadyTimes[activeItem] = Time.time + activeItem.cooldown;
            PlayUseSound(activeItem);
        }
    }

    // The sound of the active item (only when it really was used)
    void PlayUseSound(ItemData item)
    {
        if (item.useSoundPrefab != null)
            Destroy(Instantiate(item.useSoundPrefab, PlayerBody.position, Quaternion.identity), useSoundLifetime);

        if (item.useSoundClip != null)
            AudioSource.PlayClipAtPoint(item.useSoundClip,
                Camera.main != null ? Camera.main.transform.position : PlayerBody.position);
    }

    Transform PlayerBody => controller != null ? controller.transform : transform;

    bool DoHeal()
    {
        Health health = FindAnyObjectByType<Health>();
        if (health == null) return false;
        health.Add(activeItem.effectAmount);
        return true;
    }

    // Damages every enemy that is awake
    bool DoBlast()
    {
        foreach (EnemyHealth enemy in FindObjectsByType<EnemyHealth>(FindObjectsInactive.Exclude))
            enemy.TakeDamage(activeItem.effectAmount);
        return true;
    }

    // Engrenage Perdu: a huge piercing projectile toward the mouse
    bool DoGear()
    {
        PlayerShooter shooter = GetComponentInChildren<PlayerShooter>(true);
        Camera cam = Camera.main;
        if (shooter == null || shooter.shootPoint == null || cam == null || Mouse.current == null) return false;
        if (activeItem.effectPrefab == null) return false;

        Projectile prefab = activeItem.effectPrefab.GetComponent<Projectile>();
        if (prefab == null) return false;

        Plane aimPlane = new Plane(Vector3.up, shooter.shootPoint.position);
        Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (!aimPlane.Raycast(ray, out float distance)) return false;

        Vector3 direction = ray.GetPoint(distance) - shooter.shootPoint.position;
        direction.y = 0f;
        direction.Normalize();

        Projectile gear = Instantiate(prefab, shooter.shootPoint.position, Quaternion.LookRotation(direction));
        gear.pierceEnemies = true;
        gear.Launch(direction, activeItem.projectileSpeed, activeItem.projectileSize,
                    activeItem.projectileRange, activeItem.effectAmount);
        return true;
    }

    // Bombe d'Asbestos: damages every enemy around the player
    bool DoAreaDamage()
    {
        Vector3 center = PlayerBody.position;

        HashSet<EnemyHealth> alreadyHit = new HashSet<EnemyHealth>();
        foreach (Collider c in Physics.OverlapSphere(center, activeItem.radius))
        {
            EnemyHealth enemy = c.GetComponentInParent<EnemyHealth>();
            if (enemy != null && alreadyHit.Add(enemy))
                enemy.TakeDamage(activeItem.effectAmount);
        }

        // Optional visual (the asbestos circle)
        if (activeItem.effectPrefab != null)
        {
            GameObject fx = Instantiate(activeItem.effectPrefab, center + Vector3.up * 0.05f, Quaternion.identity);
            Destroy(fx, 1.5f);
        }
        return true;
    }

    // Chronomètre Cassé: every enemy stops for a few seconds
    bool DoFreeze()
    {
        EnemyChaser.FreezeAll(activeItem.duration);
        return true;
    }

    // Seringue de Mercure: lose HP now, more damage until the end of the floor
    bool DoSyringe()
    {
        Health health = FindAnyObjectByType<Health>();
        if (health == null || stats == null) return false;
        if (health.Value <= activeItem.selfDamage) return false; // can't kill yourself with it

        health.Remove(activeItem.selfDamage);
        stats.damage += activeItem.effectAmount;
        floorDamageBonus += activeItem.effectAmount;
        return true;
    }
}