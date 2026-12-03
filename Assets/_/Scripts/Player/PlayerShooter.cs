using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerStats))]
public class PlayerShooter : MonoBehaviour
{
    public Projectile projectilePrefab;
    public Transform shootPoint;

    PlayerStats stats;
    float nextShotTime;

    void Awake()
    {
        stats = GetComponent<PlayerStats>();
    }

    void Update()
    {
        if (Mouse.current == null) return;

        if (Mouse.current.leftButton.isPressed && Time.time >= nextShotTime)
        {
            Shoot();
            nextShotTime = Time.time + 1f / stats.fireRate;
        }
    }

    void Shoot()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Plane aimPlane = new Plane(Vector3.up, shootPoint.position);
        Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());

        if (!aimPlane.Raycast(ray, out float distance)) return;

        Vector3 target = ray.GetPoint(distance);
        Vector3 direction = target - shootPoint.position;
        direction.y = 0f;
        direction.Normalize();

        // Several bullets: spread evenly across a fan centered on the mouse (like EnemyShooter)
        int count = Mathf.Max(1, stats.bulletsPerShot);
        for (int i = 0; i < count; i++)
        {
            float angle = count == 1
                ? 0f
                : Mathf.Lerp(-stats.spreadAngle * 0.5f, stats.spreadAngle * 0.5f, i / (float)(count - 1));
            Vector3 bulletDirection = Quaternion.Euler(0f, angle, 0f) * direction;

            Projectile p = Instantiate(projectilePrefab, shootPoint.position, Quaternion.LookRotation(bulletDirection));

            // Poison comes from Cloche's stats (0 = none)
            p.poisonDamage = stats.poisonDamage;
            p.poisonInterval = stats.poisonInterval;
            p.poisonDuration = stats.poisonDuration;

            p.Launch(bulletDirection, stats.bulletSpeed, stats.bulletSize, stats.range, stats.damage);
        }
    }
}