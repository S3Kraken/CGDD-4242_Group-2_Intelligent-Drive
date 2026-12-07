using UnityEngine;
using UnityEngine.InputSystem.XR;

public class DefensiveDriver : MonoBehaviour, RacingDrivers
{

    public Transform[] waypoints;
    public float waypointRadius = 3f;

    public float speed = 8f;
    public float turnSpeed = 5f;
    public float acceleration = 10f;
    [Range(0.1f, 1f)] public float blockedSpeedMultiplier = 0.5f;
    public float speedMultiplier;
    public string opponentTag = "Driver";
    public float frontDistance = 8f;
    public float sideDistance = 4f;
    public float frontAngle = 25f;
    public float sensorRadius = 0.75f;
    public float sensorHeight = 0.5f;

    public float maxAvoidAngle = 40f;
    public float avoidanceSmoothing = 3f;
    public float clearDelay = 0.4f;

    private Collider driverCollider;

    private int currentWaypoint = 0;
    private int lastWaypoint = 0;
    private float currentSpeed;
    private int avoidSide = 0;
    private float avoidance = 0f;
    private float holdTimer = 0f;
    private bool bothSidesBlocked = false;
    private int lapNumber = 1;
    public int CurrentWaypoint => currentWaypoint;

    public int LapNumber => lapNumber;

    public bool avoidHotspots = true;
    private HotspotTracker hotspotTracker;

    public float DistanceToWaypoint =>
        waypoints != null && waypoints.Length > 0
        ? Vector3.Distance(transform.position, waypoints[currentWaypoint].position)
        : 0f;

    public Transform DriverTransform => transform;

    private GameObject assertiveDriver;
    private GameObject aggressiveDriver;

    public float RaceProgress
    {
        get
        {
            return waypoints != null && waypoints.Length > 0
                ? (float)currentWaypoint / waypoints.Length
                : 0f;
        }
    }

    public void ReceiveHotspotInformation()
    {
        
    }
    public void ResetDriver()
    {
        //I quickly made this, so feel free to change it to your liking
        driverCollider.enabled = false;
        transform.position = waypoints[lastWaypoint].position;
        driverCollider.enabled = true;
    }
    public void SetDriverSpeedMult(float multiplier)
    {
        speedMultiplier = multiplier;
    }

    void Start()
    {
        driverCollider = GetComponent<Collider>();
        currentSpeed = speed;
        hotspotTracker = FindFirstObjectByType<HotspotTracker>();
    }

    void Update()
    {
        if (waypoints == null || waypoints.Length == 0)
            return;

        UpdateAvoidance();

        float hotspotSteer = 0f;
        float hotspotSpeed = 1f;
        if (avoidHotspots && hotspotTracker != null)
        {
            hotspotTracker.Adjust(transform, ref hotspotSteer, ref hotspotSpeed);
        }

        Vector3 waypointDir = GetWaypointDirection();
        Vector3 direction = Quaternion.AngleAxis((avoidance + hotspotSteer) * maxAvoidAngle, Vector3.up) * waypointDir;
        direction.y = 0;

        if(speedMultiplier == 0.6)
        {
            waypointDir = GetRecoveryTarget();

            direction = waypointDir - transform.position;
            direction.y = 0f;
        }

        if (direction.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(direction.normalized);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                targetRotation,
                turnSpeed * Time.deltaTime
            );
        }

        float targetSpeed = (bothSidesBlocked ? speed * blockedSpeedMultiplier : speed) * hotspotSpeed;
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, acceleration * Time.deltaTime);

        transform.position += transform.forward * currentSpeed * Time.deltaTime * speedMultiplier;

        CheckWaypoint();
    }

    Vector3 GetWaypointDirection()
    {
        Vector3 direction = waypoints[currentWaypoint].position - transform.position;
        direction.y = 0;
        return direction.normalized;
    }

    void UpdateAvoidance()
    {
        // Sensors
        bool front = Sense(transform.forward, frontDistance);
        bool frontL = Sense(Quaternion.Euler(0, -frontAngle, 0) * transform.forward, frontDistance);
        bool frontR = Sense(Quaternion.Euler(0, frontAngle, 0) * transform.forward, frontDistance);
        bool left = Sense(-transform.right, sideDistance);
        bool right = Sense(transform.right, sideDistance);

        bool leftBlocked = left || frontL;
        bool rightBlocked = right || frontR;
        bool threat = front || leftBlocked || rightBlocked;

        bothSidesBlocked = leftBlocked && rightBlocked;

        if (threat)
        {
            holdTimer = clearDelay;

            if (avoidSide == -1 && leftBlocked) avoidSide = 0;
            if (avoidSide == 1 && rightBlocked) avoidSide = 0;

            if (avoidSide == 0)
            {
                if (!leftBlocked && !rightBlocked)
                    avoidSide = PreferredSide();
                else if (!leftBlocked)
                    avoidSide = -1;
                else if (!rightBlocked)
                    avoidSide = 1;
            }
        }
        else
        {
            holdTimer -= Time.deltaTime;
            if (holdTimer <= 0f)
                avoidSide = 0;
        }

        #region Avoid Dangerous Drivers
        //Check if we're heading towards an aggressive or assertive driver
        //if so slightly turn away from them

        float maxAngle = 1f;
        float threshold = Mathf.Cos(maxAngle * Mathf.Deg2Rad);

        if (assertiveDriver != null)
        {
            Vector3 dirToAssertive = (assertiveDriver.transform.position - transform.position).normalized;
            float dotAssertive = Vector3.Dot(transform.forward, dirToAssertive);
            if (dotAssertive > threshold)
            {
                // Turn away from assertive driver
                //Debug.Log("Turning away from assertive driver");
                holdTimer = clearDelay;
                avoidSide = -1 * (int) Mathf.Sign(Vector3.Cross(transform.forward, dirToAssertive).y);
            }
        }
        if (aggressiveDriver != null)
        {
            Vector3 dirToAggressive = (aggressiveDriver.transform.position - transform.position).normalized;
            float dotAggressive = Vector3.Dot(transform.forward, dirToAggressive);
            if (dotAggressive > threshold)
            {
                // Turn away from aggressive driver
                //Debug.Log("Turning away from aggressive driver");
                holdTimer = clearDelay;
                avoidSide = -1 * (int) Mathf.Sign(Vector3.Cross(transform.forward, dirToAggressive).y);
            }
        }
        #endregion

        avoidance = Mathf.MoveTowards(avoidance, avoidSide, avoidanceSmoothing * Time.deltaTime);
    }

    int PreferredSide()
    {
        float dot = Vector3.Dot(transform.right, GetWaypointDirection());
        return dot >= 0f ? 1 : -1;
    }

    bool Sense(Vector3 dir, float distance)
    {
        Vector3 origin = transform.position + Vector3.up * sensorHeight;

        bool hitSomething = Physics.SphereCast(origin, sensorRadius, dir, out RaycastHit hit, distance);

        bool isOpponent = hitSomething
            && hit.collider.transform.root != transform.root
            && (hit.collider.CompareTag(opponentTag) || hit.collider.transform.root.CompareTag(opponentTag));

        Debug.DrawRay(origin, dir * distance, isOpponent ? Color.red : Color.green);

        return isOpponent;
    }

    void CheckWaypoint()
    {
        if (Vector3.Distance(transform.position, waypoints[currentWaypoint].position) < waypointRadius)
        {
            lastWaypoint = currentWaypoint;
            currentWaypoint++;

            if (currentWaypoint >= waypoints.Length)
            {
                currentWaypoint = 0;
                lapNumber++;
            }
        }
    }
    private Vector3 GetRecoveryTarget()
    {
        Vector3 a = waypoints[currentWaypoint].position;
        Vector3 b = waypoints[currentWaypoint++].position;

        Vector3 ab = b - a;

        float t = Vector3.Dot(transform.position - a, ab)
            / Vector3.Dot(ab, ab);

        t = Mathf.Clamp01(t);

        Vector3 recoveryTarget = Vector3.Lerp(a, b, t);

        return recoveryTarget;
    }

    public void ReceiveDangerousDriverLocations(GameObject assertive, GameObject aggressive)
    {
        assertiveDriver = assertive;
        aggressiveDriver = aggressive;
    }
}
