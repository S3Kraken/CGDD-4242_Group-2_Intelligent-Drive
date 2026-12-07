using System.Collections.Generic;
using UnityEngine;

public class HotspotTracker : MonoBehaviour
{
    [SerializeField] private float hotspotRadius = 10f;
    [SerializeField] private int hitsForHotspot = 3;

    private const float lookAhead = 25f;
    private const float steerPush = 0.5f;
    private const float slowFactor = 0.7f;

    private RaceManager raceManager;
    private List<Vector3> hits = new List<Vector3>();
    private List<Vector3> hotspots = new List<Vector3>();

    void Start()
    {
        raceManager = FindFirstObjectByType<RaceManager>();
    }

    //CollisionSensor calls this for every car hit and wall hit
    public void RecordCollision(Vector3 point)
    {
        hits.Add(point);

        foreach (Vector3 hotspot in hotspots)
        {
            if (Flat(hotspot, point) < hotspotRadius)
            {
                return;
            }
        }

        int nearby = 0;
        foreach (Vector3 hit in hits)
        {
            if (Flat(hit, point) < hotspotRadius)
            {
                nearby++;
            }
        }

        if (nearby >= hitsForHotspot)
        {
            hotspots.Add(point);
            Debug.Log("new hotspot at " + point);

            if (raceManager != null)
            {
                raceManager.ShareHotspotInformation();
            }
        }
    }

    //pushes the turn away from a hotspot close ahead and eases off the throttle
    public void Adjust(Transform car, ref float turn, ref float forward)
    {
        foreach (Vector3 hotspot in hotspots)
        {
            Vector3 toHotspot = hotspot - car.position;
            toHotspot.y = 0f;

            if (toHotspot.magnitude > lookAhead || Vector3.Dot(car.forward, toHotspot) <= 0f)
            {
                continue;
            }

            float side = Vector3.Dot(car.right, toHotspot) > 0f ? -1f : 1f;
            turn = Mathf.Clamp(turn + side * steerPush, -1f, 1f);

            if (forward > 0f)
            {
                forward *= slowFactor;
            }
            return;
        }
    }

    private float Flat(Vector3 a, Vector3 b)
    {
        return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
    }
}