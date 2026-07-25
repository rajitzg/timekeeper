using UnityEngine;

public class TileSpawn : MonoBehaviour
{
    public GameObject[] objects;
    [Range(0, 1)]
    public float spawnChance;
    public bool onEnter = false;

    [Tooltip("If true, spawned objects use this transform's rotation (follows room mirrors and authored Z). Leave off for symmetric props like walls.")]
    public bool inheritRotation = false;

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
            Quaternion rotation = inheritRotation ? transform.rotation : Quaternion.identity;
            Instantiate(objects[Random.Range(0, objects.Length)], transform.position, rotation, transform);
        }
    }
}
