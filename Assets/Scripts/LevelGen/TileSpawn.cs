using UnityEngine;

public class TileSpawn : MonoBehaviour
{
    public GameObject[] objects;
    [Range(0, 1)]
    public float spawnChance;
    public bool onEnter = false;

    private RoomData room;
    private Animator animator;

    private void Awake()
    {
        room = GetComponentInParent<RoomData>();
        animator = GetComponent<Animator>();
    }

    private void OnEnable()
    {
        if (room != null)
        {
            room.RoomEntered += OnRoomEntered;
        }
    }

    private void OnDisable()
    {
        if (room != null)
        {
            room.RoomEntered -= OnRoomEntered;
        }
    }

    private void OnRoomEntered()
    {
        if (!onEnter)
        {
            return;
        }

        if (animator != null)
        {
            animator.SetTrigger("EnterRoom");
        }
        else
        {
            Debug.LogError("Animator is not assigned to TileSpawn on " + gameObject.name);
        }
    }

    // Animation Event on EnterRoom clip calls this for onEnter tiles.
    public void Spawn()
    {
        onEnter = false;
        if (Random.Range(0, 1f) <= spawnChance)
        {
            Instantiate(objects[Random.Range(0, objects.Length)], transform.position, Quaternion.identity, transform);
        }
    }
}
