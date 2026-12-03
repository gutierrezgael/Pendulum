using UnityEngine;

public class PlayerStats : MonoBehaviour
{
    [Header("Shooting")]
    public float fireRate = 3f;      // shots per second (higher = faster)
    public float bulletSpeed = 15f;  // how fast the ball travels
    public float bulletSize = 0.3f;  // ball diameter
    public float range = 15f;        // distance in units before the ball disappears
    public int damage = 1;           // damage per ball (items can raise this later)

    [Header("Several bullets (like EnemyShooter)")]
    public int bulletsPerShot = 1;   // 2 = two bullets at a time
    public float spreadAngle = 12f;  // degrees between the first and the last bullet of a shot

    [Header("Poison")]
    public int poisonDamage = 0;        // damage of each tick on a poisoned enemy (0 = bullets don't poison)
    public float poisonInterval = 0.5f; // seconds between two ticks
    public float poisonDuration = 2f;   // seconds the poison lasts
}