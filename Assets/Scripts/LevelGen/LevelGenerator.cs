using System;
using System.Collections.Generic;
using System.Linq;
using KaimiraGames;
using UnityEngine;

public class LevelGenerator : MonoBehaviour
{
    public Vector2Int roomSize;
    public int minFloorSize;
    public int maxFloorSize;
    public RoomData[] roomOptions;
    public float maxGenTime;

    private List<Vector2Int> filledSpots;
    private int stopGrowingFloorSize;
    private bool retryGeneration;


    void Start()
    {
        float startGenTime = Time.time;
        stopGrowingFloorSize = UnityEngine.Random.Range(minFloorSize, maxFloorSize);
        do
        {
            retryGeneration = false;
            RoomData[] rooms = FindObjectsByType<RoomData>(FindObjectsSortMode.None);
            foreach (RoomData room in rooms)
            {
                Debug.Log("destroying " + room);
                Destroy(room.gameObject);
            }

            CreateFloor();

        } while (((Time.time - maxGenTime) < startGenTime) && (retryGeneration || filledSpots.Count < minFloorSize || filledSpots.Count > maxFloorSize));

        if ((Time.time - maxGenTime) > startGenTime)
        {
            Debug.LogError("Room Generation failed. Check LevelGenerator settings");
        }

    }

    private void CreateFloor()
    {
        RoomData.Connection randomConnection = (RoomData.Connection)UnityEngine.Random.Range(0, Enum.GetNames(typeof(RoomData.Connection)).Length);
        filledSpots = new List<Vector2Int>();

        Debug.Log("Random connection: " + randomConnection);
        CreateRoom(Vector2Int.zero, randomConnection, true);
    }

    private void CreateRoom(Vector2Int necessaryRoomLocation, RoomData.Connection necessaryConnection, bool startRoom)
    {
        RoomData room;
        Quaternion orientation;
        Vector2Int roomTranslation;
        RoomData.Doors[] doors;

        //RoomData.Connection necessaryConnection = RoomData.Rotate(previousConnection, 180)[0];

        if (filledSpots.Count >= stopGrowingFloorSize)
        {
            (room, orientation, roomTranslation, doors) = RoomWithConnection(necessaryConnection, necessaryRoomLocation, 1);
        }
        else
        {
            (room, orientation, roomTranslation, doors) = RoomWithConnection(necessaryConnection, necessaryRoomLocation);
        }
        
        Vector3 roomPos = (Vector2)Vector2Int.Scale(roomTranslation, roomSize);
        var doorsList = doors.Select(d => d.door).ToList();
        bool[] isDoor = room.possibleDoors.Select(d => doorsList.Contains(d.door)).ToArray(); // could improve by just having the bit manipulation algorithm return the list
        RoomData newRoom = Instantiate(room, roomPos, orientation);
        newRoom.isDoor = isDoor;

        filledSpots.AddRange(room.spacesTaken.Select(s => s + roomTranslation));
        filledSpots.AddRange(doors.Select(d => d.vector + roomTranslation));
        filledSpots = filledSpots.Distinct().ToList();

        Debug.Log($"filled spots: {string.Join(", ", filledSpots)}, futureConnections: {string.Join(", ", doors.Select(d => d.connection))}, futureRelativeLocations: {string.Join(", ", doors.Select(d => d.vector))}");

        for(int i = 0; i < doors.Length; i++)
        {
            // consider instead checking if its not already taken in filledSpots.except new vectors
            if (startRoom || !((doors[i].connection == necessaryConnection) && (doors[i].vector + roomTranslation - RoomData.ConnectionToVector(necessaryConnection) == necessaryRoomLocation)))
            {
                Debug.Log($"Recursing, new room at {doors[i].vector + roomTranslation} ( {doors[i].vector} from {room} at {string.Join(", ", room.spacesTaken.Select(s => s + roomTranslation))} )");
                CreateRoom(doors[i].vector + roomTranslation, RoomData.Rotate(doors[i].connection, Quaternion.Euler(180, 180, 0)), false);
            }
        }
    }

    // TODO: look into overlap bug, make another condition that the number of filled spots will be less than the limit (or greated than min)
    private (RoomData, Quaternion, Vector2Int, RoomData.Doors[]) RoomWithConnection(RoomData.Connection connection, Vector2Int location, int setDoorNum = -1)
    {
        List<(RoomData, Quaternion, Vector2Int, RoomData.Doors[], float weight)> values = new List<(RoomData, Quaternion, Vector2Int, RoomData.Doors[], float)>();

        // rooms with a connection direction (vertical or horizontal) matching requirement
        RoomData[] conditionalRoomOptions = roomOptions.Where(r => Array.Exists(r.possibleDoors, c => ((int)c.connection % 2) == ((int)connection % 2))).ToArray();
        Debug.Log($"Conditional Room Options: {string.Join(", ", conditionalRoomOptions.ToList())}");
        foreach (RoomData room in conditionalRoomOptions)
        {
            if ((setDoorNum == -1) || (setDoorNum >= room.minDoors))
            {
                int minDoors = setDoorNum == -1 ? room.minDoors : setDoorNum;
                int maxDoors = setDoorNum == -1 ? room.maxDoors : setDoorNum;

                int numSubsets = 0, numValues = 0;
                Debug.Log($"min doors: {minDoors}, max doors: {maxDoors}");
                foreach (List<RoomData.Doors> doors in GetAllSubsets(room.possibleDoors, minDoors, maxDoors))
                {
                    int numOrientations = 0;

                    for (int xRot = 0; xRot < 360; xRot += 180)
                    {
                        for (int yRot = 0; yRot < 360; yRot += 180)
                        {
                            Quaternion orientation = Quaternion.Euler(xRot, yRot, 0);
                            Vector2Int[] rotatedSpacesTaken = room.GetRotatedSpacesTaken(orientation, doors.ToArray());
                            RoomData.Doors[] rotatedDoors = RoomData.RotatePossibleDoors(orientation, doors.ToArray());

                            // Debug.Log($"Room possibility: {room} rotated {orientation.eulerAngles} with connection vectors {string.Join(", ", rotatedDoors.Select(d => d.vector))} and connections {string.Join(", ", rotatedDoors.Select(d => d.connection))}");

                            // Match projected room layout to door connection
                            foreach (Vector2Int vector in rotatedDoors.Where(rd => rd.connection == connection).Select(rd => rd.vector))
                            {
                                Vector2Int translation = location - vector + RoomData.ConnectionToVector(connection);

                                // invalid if overlap, except if overlapping on current or origin connection
                                if (!filledSpots.Except(new List<Vector2Int> { location, location + RoomData.ConnectionToVector(connection) }).Intersect(rotatedSpacesTaken.Select(space => space + translation)).Any())
                                {
                                    // valid location
                                    // Debug.Log($"Valid Room possibility: {room} rotated {orientation.eulerAngles} using {vector} connection, translated {translation}");
                                    values.Add((room, orientation, translation, rotatedDoors, room.roomWeight));
                                    numOrientations++;
                                    numValues++;
                                }
                            }
                        }
                    }

                    UpdateWeights(values, numOrientations, numOrientations);

                    if (numOrientations > 0) numSubsets++;
                }

                UpdateWeights(values, numValues, numSubsets);
            }
        }

        UpdateWeights(values, values.Count, values.Select(v => v.weight).Max());

        WeightedList<(RoomData, Quaternion, Vector2Int, RoomData.Doors[])> randomizer = new();
        values.ForEach(v => randomizer.Add((v.Item1, v.Item2, v.Item3, v.Item4), (int)Math.Round(Int16.MaxValue * v.weight)));

        return randomizer.Next();
    }

    private static List<List<T>> GetAllSubsets<T>(T[] array, int minLengthInclusive, int maxLengthInclusive)
    {
        List<List<T>> allSubsets = new List<List<T>>();
        int n = array.Length;
        int numberOfSubsets = 1 << n; // Equivalent to Math.Pow(2, n)

        // Iterate from 0 to 2^n - 1
        for (int i = 0; i < numberOfSubsets; i++)
        {
            List<T> currentSubset = new List<T>();
            // Check each bit of 'i'
            for (int j = 0; j < n; j++)
            {
                // If the j-th bit of 'i' is set (1), include the j-th element 
                if ((i & (1 << j)) != 0)
                {
                    currentSubset.Add(array[j]);
                }
            }
            if ((currentSubset.Count <= maxLengthInclusive) && (currentSubset.Count >= minLengthInclusive))
            {
                allSubsets.Add(currentSubset);
            }
        }
        return allSubsets;
    }

    private static void UpdateWeights(List<(RoomData, Quaternion, Vector2Int, RoomData.Doors[], float weight)> randomizer, int n, float divisor)
    {
        var subset = randomizer.TakeLast(n).ToList();
        for (int i = 0; i < subset.Count; i++)
        {
            var item = subset[i];
            randomizer[i + randomizer.Count - subset.Count] = (item.Item1, item.Item2, item.Item3, item.Item4, item.weight / divisor);
        }
    }
}
