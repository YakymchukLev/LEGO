using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace LegoPuzzle.Runtime
{
    /// <summary>
    /// Right-hand lane follower with single-entry junction slots.
    /// Anti-deadlock is a rare last resort (not a normal turn mechanic).
    /// </summary>
    public class CityRoadTraffic : MonoBehaviour
    {
        private const string CarTag = "Car";
        private const float ArriveDistance = 1.35f;
        private const float LookAhead = 14f;
        private const float LaneWaitBreak = 6f;
        private const float StuckTime = 4.5f;
        private const float SameLaneLateral = 2.4f;
        private const float JunctionDeadlockTime = 12f;

        private sealed class Driver
        {
            public Transform Transform;
            public float CruiseSpeed;
            public int EdgeId = -1;
            public int WaypointIndex;
            public float StuckTimer;
            public float WaitTimer;
            public bool WaitingAtJunction;
            public int ReservedJunction = -1;
            public Vector3 LastPosition;
            public float SpawnStagger;
        }

        [SerializeField] private CityRoadNetwork network;
        [SerializeField] private float stopDistance = 6f;
        [SerializeField] private float slowDistance = 10f;
        [SerializeField] private float junctionApproach = 10f;

        private readonly List<Driver> drivers = new List<Driver>(64);
        private readonly Dictionary<int, Driver> junctionSlots = new Dictionary<int, Driver>(32);

        public static void EnsureInScene()
        {
            CityRoadNetwork.FindOrCreate();

            if (FindAnyObjectByType<CityRoadTraffic>(FindObjectsInactive.Include) != null)
                return;

            var go = new GameObject("CityRoadTraffic");
            go.AddComponent<CityRoadTraffic>();
        }

        private void Start()
        {
            EnsureNetwork();
            CollectCars();
            SpreadInitialBindings();
        }

        private void LateUpdate()
        {
            if (network == null || !network.HasGraph) return;

            float dt = Time.deltaTime;
            float now = Time.time;
            for (int i = 0; i < drivers.Count; i++)
                Tick(drivers[i], dt, now);
        }

        private void EnsureNetwork()
        {
            if (network == null)
                network = FindAnyObjectByType<CityRoadNetwork>(FindObjectsInactive.Include);

            if (network == null)
                network = CityRoadNetwork.FindOrCreate();

            network.EnsureCityRoot();
            network.BakeFromRoads();
        }

        private void CollectCars()
        {
            drivers.Clear();
            junctionSlots.Clear();

            Transform[] all;
            try
            {
                all = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            }
            catch (UnityException)
            {
                Debug.LogWarning("[CityRoadTraffic] Failed to scan transforms.");
                return;
            }

            bool carTagMissing = false;
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null || !t.gameObject.scene.IsValid()) continue;

                bool isCar;
                try
                {
                    isCar = t.CompareTag(CarTag);
                }
                catch (UnityException)
                {
                    carTagMissing = true;
                    break;
                }

                if (!isCar) continue;
                if (t.parent != null && t.parent.CompareTag(CarTag))
                    continue;

                GameObject go = t.gameObject;

                NavMeshAgent agent = go.GetComponent<NavMeshAgent>();
                if (agent != null)
                {
                    agent.enabled = false;
                    agent.updatePosition = false;
                    agent.updateRotation = false;
                }

                Rigidbody body = go.GetComponent<Rigidbody>();
                if (body == null)
                    body = go.GetComponentInChildren<Rigidbody>();
                if (body != null)
                {
                    body.isKinematic = true;
                    body.useGravity = false;
                    body.interpolation = RigidbodyInterpolation.Interpolate;
                }

                drivers.Add(new Driver
                {
                    Transform = t,
                    CruiseSpeed = Random.Range(6.5f, 10f),
                    EdgeId = -1,
                    WaypointIndex = 0,
                    StuckTimer = 0f,
                    WaitTimer = 0f,
                    WaitingAtJunction = false,
                    ReservedJunction = -1,
                    LastPosition = t.position,
                    SpawnStagger = Random.Range(0f, 1.2f)
                });
            }

            if (carTagMissing)
                Debug.LogWarning("[CityRoadTraffic] Tag 'Car' is missing.");

            Debug.Log($"[CityRoadTraffic] Cars={drivers.Count}, graph={(network != null && network.HasGraph)}");
        }

        private void SpreadInitialBindings()
        {
            if (network == null || !network.HasGraph) return;

            for (int i = drivers.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                Driver tmp = drivers[i];
                drivers[i] = drivers[j];
                drivers[j] = tmp;
            }

            var occupied = new HashSet<long>();
            for (int i = 0; i < drivers.Count; i++)
            {
                Driver driver = drivers[i];
                if (driver.Transform == null || !driver.Transform.gameObject.activeInHierarchy)
                    continue;
                BindToNearestLane(driver, occupied, forceSnap: true);
            }
        }

        private void Tick(Driver driver, float dt, float now)
        {
            if (driver.Transform == null) return;
            if (!driver.Transform.gameObject.activeInHierarchy) return;
            if (now < driver.SpawnStagger) return;

            if (driver.EdgeId < 0)
            {
                BindToNearestLane(driver, null, forceSnap: true);
                return;
            }

            if (!network.TryGetWaypoint(driver.EdgeId, driver.WaypointIndex, out Vector3 target))
            {
                BindToNearestLane(driver, null, forceSnap: true);
                return;
            }

            ReleaseJunctionIfCleared(driver);

            Vector3 pos = driver.Transform.position;
            Vector3 toTarget = target - pos;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;

            if (dist <= ArriveDistance)
            {
                AdvanceWaypoint(driver);
                driver.StuckTimer = 0f;
                driver.WaitTimer = 0f;
                driver.WaitingAtJunction = false;
                driver.LastPosition = driver.Transform.position;
                return;
            }

            Vector3 dir = toTarget / Mathf.Max(dist, 0.001f);
            float laneFactor = SameLaneSpacingFactor(driver, dir);
            float junctionFactor = JunctionSlotFactor(driver, out bool waitingJunction);
            float speedFactor = Mathf.Min(laneFactor, junctionFactor);
            driver.WaitingAtJunction = waitingJunction;

            if (speedFactor < 0.05f)
            {
                driver.WaitTimer += dt;

                // Stale slot recovery first (no teleport).
                if (waitingJunction)
                    TryClearStaleJunctionHolder(driver);

                // Rare last resort only after a long real wait.
                if (waitingJunction && driver.WaitTimer >= JunctionDeadlockTime)
                {
                    driver.WaitTimer = 0f;
                    AntiDeadlockSkipPastJunction(driver);
                    return;
                }

                if (!waitingJunction && driver.WaitTimer >= LaneWaitBreak)
                {
                    driver.WaitTimer = 0f;
                    NudgeAlongLane(driver);
                }

                driver.LastPosition = driver.Transform.position;
                return;
            }

            driver.WaitTimer = 0f;
            float speed = driver.CruiseSpeed * speedFactor;
            Vector3 next = pos + dir * (speed * dt);
            next.y = pos.y;

            Vector3 lanePull = target - next;
            lanePull.y = 0f;
            Vector3 lateral = lanePull - Vector3.Dot(lanePull, dir) * dir;
            next += Vector3.ClampMagnitude(lateral, Mathf.Max(speed * dt, 0.05f));

            driver.Transform.position = next;

            if (dir.sqrMagnitude > 0.0001f)
            {
                Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
                driver.Transform.rotation = Quaternion.Slerp(driver.Transform.rotation, look, 1f - Mathf.Exp(-10f * dt));
            }

            float moved = HorizontalDistance(driver.LastPosition, driver.Transform.position);
            driver.LastPosition = driver.Transform.position;

            if (moved < 0.015f)
                driver.StuckTimer += dt;
            else
                driver.StuckTimer = Mathf.Max(0f, driver.StuckTimer - dt);

            // Soft nudge only — never teleport on short stalls (that killed turning).
            if (driver.StuckTimer >= StuckTime && !driver.WaitingAtJunction)
            {
                driver.StuckTimer = 0f;
                NudgeAlongLane(driver);
            }
        }

        private float SameLaneSpacingFactor(Driver self, Vector3 forward)
        {
            float factor = 1f;
            Vector3 origin = self.Transform.position;

            for (int i = 0; i < drivers.Count; i++)
            {
                Driver other = drivers[i];
                if (other == self || other.Transform == null) continue;
                if (!other.Transform.gameObject.activeInHierarchy) continue;
                if (other.EdgeId != self.EdgeId) continue;

                Vector3 to = other.Transform.position - origin;
                to.y = 0f;
                float d = to.magnitude;
                if (d < 0.01f || d > LookAhead) continue;

                float ahead = Vector3.Dot(to / d, forward);
                if (ahead < 0.6f) continue;

                float lateral = Vector3.Cross(forward, to).magnitude;
                if (lateral > SameLaneLateral) continue;

                if (other.WaypointIndex < self.WaypointIndex) continue;

                if (d < stopDistance)
                    return 0f;
                if (d < slowDistance)
                    factor = Mathf.Min(factor, Mathf.InverseLerp(stopDistance, slowDistance, d));
            }

            return factor;
        }

        private float JunctionSlotFactor(Driver self, out bool waiting)
        {
            waiting = false;
            if (!network.TryGetEdge(self.EdgeId, out CityRoadNetwork.Edge edge))
                return 1f;

            int toNode = edge.toNode;
            if (!network.IsJunctionNode(toNode))
                return 1f;

            Vector3 junction = network.GetNodePosition(toNode);
            float radius = Mathf.Max(5f, network.JunctionRadius);
            float distToJunction = HorizontalDistance(self.Transform.position, junction);

            bool selfInside = distToJunction <= radius;
            bool selfApproaching = distToJunction <= junctionApproach;
            int lastWp = GetLastWaypointIndex(self.EdgeId);
            bool nearEnd = self.WaypointIndex >= Mathf.Max(0, lastWp - 1);

            if (!selfInside && !selfApproaching && !nearEnd)
                return 1f;

            if (self.ReservedJunction == toNode)
                return 1f;

            if (TryAcquireJunction(toNode, self))
                return 1f;

            if (junctionSlots.TryGetValue(toNode, out Driver holder) && holder != null && holder != self)
            {
                if (IsDriverInactive(holder) || !IsHolderStillUsingJunction(holder, toNode, radius))
                {
                    ReleaseJunction(toNode, holder);
                    if (TryAcquireJunction(toNode, self))
                        return 1f;
                }

                waiting = true;
                return 0f;
            }

            return 1f;
        }

        private static bool IsDriverInactive(Driver driver)
        {
            return driver == null
                   || driver.Transform == null
                   || !driver.Transform.gameObject.activeInHierarchy;
        }

        private bool IsHolderStillUsingJunction(Driver holder, int nodeId, float radius)
        {
            if (IsDriverInactive(holder)) return false;

            float dist = HorizontalDistance(holder.Transform.position, network.GetNodePosition(nodeId));
            if (dist <= radius * 1.35f) return true;

            // Holder still approaching this node on an edge that ends there.
            if (network.TryGetEdge(holder.EdgeId, out CityRoadNetwork.Edge edge) && edge.toNode == nodeId)
                return dist <= junctionApproach;

            return false;
        }

        private bool TryAcquireJunction(int nodeId, Driver driver)
        {
            if (junctionSlots.TryGetValue(nodeId, out Driver holder))
            {
                if (holder == driver) return true;
                if (!IsDriverInactive(holder) && IsHolderStillUsingJunction(holder, nodeId, Mathf.Max(5f, network.JunctionRadius)))
                    return false;
            }

            junctionSlots[nodeId] = driver;
            driver.ReservedJunction = nodeId;
            return true;
        }

        private void ReleaseJunction(int nodeId, Driver driver)
        {
            if (nodeId < 0) return;
            if (junctionSlots.TryGetValue(nodeId, out Driver holder) && (holder == driver || IsDriverInactive(holder)))
                junctionSlots.Remove(nodeId);
            if (driver != null && driver.ReservedJunction == nodeId)
                driver.ReservedJunction = -1;
        }

        private void ReleaseJunctionIfCleared(Driver driver)
        {
            if (driver.ReservedJunction < 0) return;

            int nodeId = driver.ReservedJunction;
            if (!network.TryGetEdge(driver.EdgeId, out CityRoadNetwork.Edge edge))
            {
                ReleaseJunction(nodeId, driver);
                return;
            }

            // Still heading into this junction — keep slot through the turn onto the next edge.
            if (edge.toNode == nodeId)
                return;

            // Left via an outgoing edge from this junction: release once we've moved a bit along it.
            if (edge.fromNode == nodeId)
            {
                if (driver.WaypointIndex >= 1)
                    ReleaseJunction(nodeId, driver);
                return;
            }

            float dist = HorizontalDistance(driver.Transform.position, network.GetNodePosition(nodeId));
            if (dist > network.JunctionRadius * 1.4f)
                ReleaseJunction(nodeId, driver);
        }

        private void TryClearStaleJunctionHolder(Driver waiter)
        {
            if (!network.TryGetEdge(waiter.EdgeId, out CityRoadNetwork.Edge edge)) return;
            int nodeId = edge.toNode;
            if (!junctionSlots.TryGetValue(nodeId, out Driver holder) || holder == null || holder == waiter)
                return;

            float radius = Mathf.Max(5f, network.JunctionRadius);
            if (IsDriverInactive(holder) || !IsHolderStillUsingJunction(holder, nodeId, radius))
            {
                ReleaseJunction(nodeId, holder);
                TryAcquireJunction(nodeId, waiter);
            }
        }

        /// <summary>
        /// Advance one/two waypoints without jumping to another edge (preserves turns).
        /// </summary>
        private void NudgeAlongLane(Driver driver)
        {
            if (driver.EdgeId < 0) return;

            if (!network.IsLastWaypoint(driver.EdgeId, driver.WaypointIndex))
            {
                driver.WaypointIndex = Mathf.Min(driver.WaypointIndex + 1, GetLastWaypointIndex(driver.EdgeId));
                if (network.TryGetWaypoint(driver.EdgeId, driver.WaypointIndex, out Vector3 wp))
                {
                    // Soft move — don't Snap/teleport; just retarget by stepping a bit closer.
                    Vector3 pos = driver.Transform.position;
                    Vector3 delta = wp - pos;
                    delta.y = 0f;
                    if (delta.sqrMagnitude > 0.01f)
                    {
                        Vector3 step = Vector3.ClampMagnitude(delta, 2.5f);
                        driver.Transform.position = pos + step;
                        driver.Transform.rotation = Quaternion.LookRotation(delta.normalized, Vector3.up);
                        driver.LastPosition = driver.Transform.position;
                    }
                }

                return;
            }

            // At end of edge: pick next edge normally (this is how turns happen).
            int next = network.PickNextEdge(driver.EdgeId);
            if (next < 0) return;
            driver.EdgeId = next;
            driver.WaypointIndex = 0;
        }

        /// <summary>
        /// Last-resort only: clear slot and continue from the start of a chosen outgoing edge
        /// (still a turn choice — not a mid-edge teleport).
        /// </summary>
        private void AntiDeadlockSkipPastJunction(Driver driver)
        {
            int blockedNode = -1;
            if (driver.ReservedJunction >= 0)
                blockedNode = driver.ReservedJunction;
            else if (network.TryGetEdge(driver.EdgeId, out CityRoadNetwork.Edge edge) && network.IsJunctionNode(edge.toNode))
                blockedNode = edge.toNode;

            if (blockedNode >= 0)
            {
                if (junctionSlots.TryGetValue(blockedNode, out Driver holder) && holder != null && holder != driver)
                    ReleaseJunction(blockedNode, holder);
                ReleaseJunction(blockedNode, driver);
            }

            int nextEdge = -1;
            if (blockedNode >= 0 && blockedNode < network.Nodes.Count)
            {
                var node = network.Nodes[blockedNode];
                if (node.outgoingEdgeIds != null && node.outgoingEdgeIds.Count > 0)
                {
                    // Prefer non-U-turn if we know incoming edge.
                    Vector3 incoming = Vector3.forward;
                    int incomingFrom = -1;
                    if (network.TryGetEdge(driver.EdgeId, out CityRoadNetwork.Edge cur))
                    {
                        incoming = network.GetEdgeDirection(cur);
                        incomingFrom = cur.fromNode;
                    }

                    float best = -999f;
                    for (int i = 0; i < node.outgoingEdgeIds.Count; i++)
                    {
                        int id = node.outgoingEdgeIds[i];
                        if (!network.TryGetEdge(id, out CityRoadNetwork.Edge outEdge)) continue;
                        float score = Vector3.Dot(incoming, network.GetEdgeDirection(outEdge));
                        if (incomingFrom >= 0 && outEdge.toNode == incomingFrom) score -= 2f;
                        if (score > best)
                        {
                            best = score;
                            nextEdge = id;
                        }
                    }
                }
            }

            if (nextEdge < 0)
                nextEdge = network.PickNextEdge(driver.EdgeId);

            if (nextEdge < 0)
            {
                NudgeAlongLane(driver);
                return;
            }

            driver.EdgeId = nextEdge;
            driver.WaypointIndex = 0;
            driver.WaitTimer = 0f;
            driver.StuckTimer = 0f;
            driver.WaitingAtJunction = false;

            // Place at the FIRST waypoint of the outgoing lane — starts a proper turn/drive, not mid-map warp.
            if (network.TryGetWaypoint(driver.EdgeId, 0, out Vector3 wp))
            {
                Vector3 pos = driver.Transform.position;
                Vector3 blended = Vector3.Lerp(pos, wp, 0.65f);
                blended.y = pos.y;
                Vector3 dir = network.GetEdgeDirection(network.Edges[driver.EdgeId]);
                SnapTo(driver, blended, dir);
            }
        }

        private void AdvanceWaypoint(Driver driver)
        {
            if (network.IsLastWaypoint(driver.EdgeId, driver.WaypointIndex))
            {
                int nextEdge = network.PickNextEdge(driver.EdgeId);
                if (nextEdge < 0)
                {
                    BindToNearestLane(driver, null, forceSnap: false);
                    return;
                }

                driver.EdgeId = nextEdge;
                driver.WaypointIndex = 0;
            }
            else
            {
                driver.WaypointIndex++;
            }
        }

        private int GetLastWaypointIndex(int edgeId)
        {
            if (network == null || edgeId < 0 || edgeId >= network.Edges.Count)
                return 0;
            var wps = network.Edges[edgeId].laneWaypoints;
            return wps != null && wps.Count > 0 ? wps.Count - 1 : 0;
        }

        private void BindToNearestLane(Driver driver, HashSet<long> occupied, bool forceSnap)
        {
            if (network == null || !network.HasGraph || driver.Transform == null)
                return;

            if (driver.ReservedJunction >= 0)
                ReleaseJunction(driver.ReservedJunction, driver);

            Transform t = driver.Transform;
            if (!network.FindNearestLane(t.position, t.forward, out int edgeId, out int wp))
                return;

            if (occupied != null)
            {
                for (int attempt = 0; attempt < 14; attempt++)
                {
                    long key = ((long)edgeId << 32) | (uint)(wp / 2);
                    if (!occupied.Contains(key))
                    {
                        occupied.Add(key);
                        break;
                    }

                    if (!network.IsLastWaypoint(edgeId, wp))
                    {
                        wp = Mathf.Min(wp + 2, GetLastWaypointIndex(edgeId));
                        continue;
                    }

                    int alt = network.PickNextEdge(edgeId);
                    if (alt < 0) break;
                    edgeId = alt;
                    wp = Random.Range(0, Mathf.Max(1, GetLastWaypointIndex(alt) + 1));
                }
            }

            driver.EdgeId = edgeId;
            driver.WaypointIndex = wp;
            driver.StuckTimer = 0f;
            driver.WaitTimer = 0f;
            driver.WaitingAtJunction = false;

            if (!network.TryGetWaypoint(edgeId, wp, out Vector3 lanePoint))
                return;

            Vector3 dir = network.GetEdgeDirection(network.Edges[edgeId]);
            if (forceSnap || HorizontalDistance(t.position, lanePoint) > 8f)
                SnapTo(driver, lanePoint, dir);
            else if (dir.sqrMagnitude > 0.001f)
                t.rotation = Quaternion.LookRotation(dir, Vector3.up);

            driver.LastPosition = t.position;
        }

        private static void SnapTo(Driver driver, Vector3 position, Vector3 dir)
        {
            driver.Transform.position = position;
            if (dir.sqrMagnitude > 0.001f)
                driver.Transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            driver.LastPosition = position;
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
    }
}
