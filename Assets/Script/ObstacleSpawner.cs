using System.Collections.Generic;
using UnityEngine;

public class ObstacleSpawner : MonoBehaviour
{
    public Transform player;
    public GameObject obstaclePrefab;
    public GameObject[] obstacleVariants;
    public float spawnAheadDistance = 25f;
    public float firstObstacleX = 12f;
    public float minGap = 5.5f;
    public float maxGap = 7f;
    [Header("불규칙 장애물 패턴")]
    [Range(1, 2)] public int minPatternCount = 1;
    [Range(1, 2)] public int maxPatternCount = 2;
    public float minPatternGap = 1.2f;
    public float maxPatternGap = 1.5f;
    private int remainingInPattern;
    private int patternId;
    private float safeJumpGap;

    public float obstacleY = -2.5f;
    public float deleteBehindDistance = 15f;

    private sealed class Obstacle
    {
        public GameObject gameObject;
        public Transform transform;
        public Rigidbody2D body;
        public Stack<Obstacle> pool;
        public int patternId;
    }

    private float nextSpawnX;
    private readonly List<Obstacle> obstacles = new List<Obstacle>();
    private readonly Dictionary<GameObject, Stack<Obstacle>> pools = new Dictionary<GameObject, Stack<Obstacle>>();

    private void Start()
    {
        nextSpawnX = player.position.x + firstObstacleX;
        safeJumpGap = 1f;
        RunnerPlayer runner = player.GetComponent<RunnerPlayer>();
        if (runner != null) runner.obstacleSpawner = this;
        Rigidbody2D body = player.GetComponent<Rigidbody2D>();
        if (runner != null && body != null)
        {
            float gravity = Mathf.Abs(Physics2D.gravity.y * body.gravityScale);
            if (gravity > 0.01f)
                safeJumpGap = Mathf.Abs(runner.runSpeed) * (2f * runner.jumpPower / gravity + 0.12f);
        }
    }

    private void Update()
    {
        if (player == null || SettingsMenu.BlocksGameplay) return;
        float playerX = player.position.x;
        // Recycle before spawning so a collision this frame can free an instance immediately.
        for (int i = obstacles.Count - 1; i >= 0; i--)
        {
            Obstacle obstacle = obstacles[i];
            if (obstacle.gameObject == null)
            {
                obstacles.RemoveAt(i);
                continue;
            }
            if (!obstacle.gameObject.activeSelf || obstacle.transform.position.x < playerX - deleteBehindDistance)
            {
                obstacle.gameObject.SetActive(false);
                obstacle.pool.Push(obstacle);
                obstacles.RemoveAt(i);
            }
        }
        while (nextSpawnX <= playerX + spawnAheadDistance)
        {
            if (remainingInPattern <= 0)
            {
                int low = Mathf.Clamp(minPatternCount, 1, 2);
                int high = Mathf.Clamp(maxPatternCount, low, 2);
                remainingInPattern = Random.Range(low, high + 1);
                patternId++;
            }
            GameObject prefab = obstacleVariants != null && obstacleVariants.Length > 0
                ? obstacleVariants[Random.Range(0, obstacleVariants.Length)] : obstaclePrefab;
            if (prefab == null) return;
            if (!pools.TryGetValue(prefab, out Stack<Obstacle> pool))
            {
                pool = new Stack<Obstacle>();
                pools.Add(prefab, pool);
            }
            Vector3 position = new Vector3(nextSpawnX, obstacleY, 0f);
            Obstacle obstacle;
            if (pool.Count > 0)
            {
                obstacle = pool.Pop();
                obstacle.transform.SetPositionAndRotation(position, Quaternion.identity);
                if (obstacle.body != null)
                {
                    obstacle.body.linearVelocity = Vector2.zero;
                    obstacle.body.angularVelocity = 0f;
                }
                obstacle.gameObject.SetActive(true);
            }
            else
            {
                GameObject instance = Instantiate(prefab, position, Quaternion.identity, transform);
                obstacle = new Obstacle { gameObject = instance, transform = instance.transform,
                    body = instance.GetComponent<Rigidbody2D>(), pool = pool };
            }
            obstacle.patternId = patternId;
            obstacles.Add(obstacle);
            remainingInPattern--;
            // Close obstacles form one jumpable cluster; leave landing space between clusters.
            float minimum = remainingInPattern > 0 ? Mathf.Max(1.2f, minPatternGap) : Mathf.Max(safeJumpGap, minGap);
            float maximum = Mathf.Max(minimum, remainingInPattern > 0 ? maxPatternGap : maxGap);
            nextSpawnX += Random.Range(minimum, maximum);
        }
    }

    public bool RemoveHitGroup(Collider2D hit)
    {
        Obstacle target = null;
        for (int i = 0; i < obstacles.Count; i++)
        {
            Obstacle candidate = obstacles[i];
            if (hit.transform == candidate.transform || hit.transform.IsChildOf(candidate.transform))
            {
                target = candidate;
                break;
            }
        }
        if (target == null || !target.gameObject.activeSelf) return false;
        for (int i = 0; i < obstacles.Count; i++)
            if (obstacles[i].patternId == target.patternId)
                obstacles[i].gameObject.SetActive(false);
        // A short spawn-ahead setting may leave part of this group unspawned.
        if (target.patternId == patternId && remainingInPattern > 0)
        {
            remainingInPattern = 0;
            nextSpawnX = Mathf.Max(nextSpawnX, target.transform.position.x +
                Mathf.Max(safeJumpGap, minGap));
        }
        return true;
    }
}
