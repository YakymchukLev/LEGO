using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace LegoPuzzle.Runtime
{
    /// <summary>
    /// Directed road graph with right-hand lane waypoints for menu city traffic.
    /// </summary>
    [DisallowMultipleComponent]
    public class CityRoadNetwork : MonoBehaviour
    {
        public const string DefaultObjectName = "CityRoadNetwork";

        [Serializable]
        public class Node
        {
            public Vector3 position;
            public List<int> outgoingEdgeIds = new List<int>(4);
        }

        [Serializable]
        public class Edge
        {
            public int fromNode;
            public int toNode;
            public float laneOffset;
            public float length;
            public List<Vector3> laneWaypoints = new List<Vector3>(8);
        }

        [Header("Bake")]
        [SerializeField] private Transform cityRoot;
        [Tooltip("Half-width from road center to each lane (gizmo lines + car paths). ~1.9 is mid between curb and center line.")]
        [SerializeField] private float laneOffset = 1.9f;
        [SerializeField] private float waypointSpacing = 7f;
        [SerializeField] private float nodeMergeRadius = 3.25f;
        [SerializeField] private float navSampleRadius = 0.85f;
        [SerializeField] private float minSegmentLength = 2.5f;
        [SerializeField] private float bridgeMaxGap = 28f;
        [SerializeField] private float bridgeMinGap = 10f;
        [SerializeField] private float boundsInset = 1.1f; // shrink piece bounds away from curb/sidewalk
        [SerializeField] private float junctionRadius = 7.5f;

        [Header("Debug")]
        [SerializeField] private bool drawGizmos = true;

        [SerializeField] private List<Node> nodes = new List<Node>();
        [SerializeField] private List<Edge> edges = new List<Edge>();

        public IReadOnlyList<Node> Nodes => nodes;
        public IReadOnlyList<Edge> Edges => edges;
        public bool HasGraph => nodes != null && edges != null && nodes.Count > 0 && edges.Count > 0;
        public float LaneOffset => laneOffset;
        public float JunctionRadius => junctionRadius;

        public bool TryGetEdge(int edgeId, out Edge edge)
        {
            edge = null;
            if (!IsValidEdge(edgeId)) return false;
            edge = edges[edgeId];
            return true;
        }

        public Vector3 GetNodePosition(int nodeId)
        {
            if (nodes == null || nodeId < 0 || nodeId >= nodes.Count)
                return Vector3.zero;
            return nodes[nodeId].position;
        }

        public bool IsJunctionNode(int nodeId)
        {
            if (nodes == null || nodeId < 0 || nodeId >= nodes.Count) return false;
            // Unique neighbors via undirected links.
            var neighbors = new HashSet<int>();
            for (int e = 0; e < edges.Count; e++)
            {
                Edge edge = edges[e];
                if (edge.fromNode == nodeId) neighbors.Add(edge.toNode);
                else if (edge.toNode == nodeId) neighbors.Add(edge.fromNode);
            }

            return neighbors.Count >= 3;
        }

        public static CityRoadNetwork FindOrCreate()
        {
            var existing = FindAnyObjectByType<CityRoadNetwork>(FindObjectsInactive.Include);
            if (existing != null)
                return existing;

            var go = new GameObject(DefaultObjectName);
            return go.AddComponent<CityRoadNetwork>();
        }

        public void EnsureCityRoot()
        {
            if (cityRoot != null) return;
            GameObject city = GameObject.Find(CityDistrictProgressController.CityRootName);
            if (city != null)
                cityRoot = city.transform;
        }

        /// <summary>
        /// Rebuilds nodes/edges from Road* pieces under BuildCity.
        /// </summary>
        public int BakeFromRoads()
        {
            EnsureCityRoot();
            nodes = new List<Node>();
            edges = new List<Edge>();

            if (cityRoot == null)
            {
                Debug.LogWarning("[CityRoadNetwork] BuildCity not found.");
                return 0;
            }

            var segments = new List<RoadSegment>(256);
            CollectRoadSegments(cityRoot, segments, boundsInset);
            if (segments.Count == 0)
            {
                Debug.LogWarning("[CityRoadNetwork] No Road* segments found.");
                return 0;
            }

            // Pull endpoints that landed on sidewalk/off-mesh back toward the segment mid (on NavMesh).
            for (int i = 0; i < segments.Count; i++)
            {
                RoadSegment seg = segments[i];
                seg.a = SnapEndpointOntoNavMesh(seg.a, seg.b);
                seg.b = SnapEndpointOntoNavMesh(seg.b, seg.a);
                segments[i] = seg;
            }

            // Cluster endpoints, but never collapse both ends of the same segment.
            var clusterPositions = new List<Vector3>(segments.Count * 2);
            var endToCluster = new int[segments.Count * 2];
            float mergeSqr = nodeMergeRadius * nodeMergeRadius;

            for (int i = 0; i < segments.Count; i++)
            {
                int clusterA = FindOrCreateCluster(segments[i].a, clusterPositions, mergeSqr, forbidden: -1);
                int clusterB = FindOrCreateCluster(segments[i].b, clusterPositions, mergeSqr, forbidden: clusterA);

                // If B still landed on A (degenerate), force a distinct node at B.
                if (clusterB == clusterA)
                {
                    clusterB = clusterPositions.Count;
                    clusterPositions.Add(segments[i].b);
                }

                endToCluster[i * 2] = clusterA;
                endToCluster[i * 2 + 1] = clusterB;
            }

            for (int i = 0; i < clusterPositions.Count; i++)
            {
                Vector3 pos = clusterPositions[i];
                if (!TrySnapToNavMesh(ref pos, Mathf.Max(2.5f, navSampleRadius * 3f)))
                {
                    // Leave as-is; edge bake will further clamp.
                }

                nodes.Add(new Node { position = pos, outgoingEdgeIds = new List<int>(4) });
            }

            var linkKeys = new HashSet<long>();
            int horizontalLinks = 0;
            int verticalLinks = 0;

            for (int i = 0; i < segments.Count; i++)
            {
                int clusterA = endToCluster[i * 2];
                int clusterB = endToCluster[i * 2 + 1];
                if (clusterA == clusterB) continue;

                long key = PackUndirected(clusterA, clusterB);
                if (!linkKeys.Add(key)) continue;

                Vector3 na = nodes[clusterA].position;
                Vector3 nb = nodes[clusterB].position;
                float dist = HorizontalDistance(na, nb);
                if (dist < minSegmentLength) continue;

                CreateDirectedEdge(clusterA, clusterB);
                CreateDirectedEdge(clusterB, clusterA);

                if (IsMostlyHorizontal(na, nb)) horizontalLinks++;
                else verticalLinks++;
            }

            // Bridge gaps between nearby cardinal-aligned nodes (fills missing E-W / N-S spans).
            int bridges = BridgeCardinalGaps(linkKeys, ref horizontalLinks, ref verticalLinks);

            Debug.Log(
                $"[CityRoadNetwork] Baked nodes={nodes.Count} edges={edges.Count} " +
                $"segments={segments.Count} H-links={horizontalLinks} V-links={verticalLinks} bridges={bridges}");
            return edges.Count;
        }

        private static int FindOrCreateCluster(Vector3 point, List<Vector3> clusters, float mergeSqr, int forbidden)
        {
            int found = -1;
            float best = mergeSqr;
            for (int c = 0; c < clusters.Count; c++)
            {
                if (c == forbidden) continue;
                float d = HorizontalDistanceSqr(clusters[c], point);
                if (d > best) continue;
                best = d;
                found = c;
            }

            if (found < 0)
            {
                clusters.Add(point);
                return clusters.Count - 1;
            }

            // Pull cluster centroid toward new endpoint (XZ only).
            Vector3 merged = clusters[found];
            merged.x = (merged.x + point.x) * 0.5f;
            merged.z = (merged.z + point.z) * 0.5f;
            merged.y = (merged.y + point.y) * 0.5f;
            clusters[found] = merged;
            return found;
        }

        private int BridgeCardinalGaps(HashSet<long> linkKeys, ref int horizontalLinks, ref int verticalLinks)
        {
            int added = 0;
            float maxGap = Mathf.Max(bridgeMaxGap, minSegmentLength * 2f);
            float minGap = Mathf.Max(bridgeMinGap, minSegmentLength * 2f);

            for (int a = 0; a < nodes.Count; a++)
            {
                for (int b = a + 1; b < nodes.Count; b++)
                {
                    Vector3 pa = nodes[a].position;
                    Vector3 pb = nodes[b].position;
                    float dist = HorizontalDistance(pa, pb);
                    // Skip adjacent parallel-lane spacing; only bridge real street spans.
                    if (dist < minGap || dist > maxGap) continue;

                    float dx = Mathf.Abs(pa.x - pb.x);
                    float dz = Mathf.Abs(pa.z - pb.z);
                    bool horizontal = dx >= dz * 2.2f && dz <= nodeMergeRadius * 1.25f;
                    bool vertical = dz >= dx * 2.2f && dx <= nodeMergeRadius * 1.25f;
                    if (!horizontal && !vertical) continue;

                    long key = PackUndirected(a, b);
                    if (!linkKeys.Add(key)) continue;

                    // Only bridge when NavMesh can walk the corridor.
                    if (!NavMesh.CalculatePath(pa, pb, NavMesh.AllAreas, ScratchPath()) ||
                        ScratchPath().status != NavMeshPathStatus.PathComplete)
                    {
                        linkKeys.Remove(key);
                        continue;
                    }

                    // Reject bridges that cut through lots (path much longer than straight).
                    float pathLen = PathLength(ScratchPath());
                    if (pathLen > dist * 1.45f + 2f)
                    {
                        linkKeys.Remove(key);
                        continue;
                    }

                    CreateDirectedEdge(a, b);
                    CreateDirectedEdge(b, a);
                    added++;
                    if (horizontal) horizontalLinks++;
                    else verticalLinks++;
                }
            }

            return added;
        }

        private NavMeshPath scratchPath;

        private NavMeshPath ScratchPath()
        {
            if (scratchPath == null)
                scratchPath = new NavMeshPath();
            return scratchPath;
        }

        private static float PathLength(NavMeshPath path)
        {
            if (path == null || path.corners == null || path.corners.Length < 2)
                return float.MaxValue;

            float sum = 0f;
            for (int i = 1; i < path.corners.Length; i++)
                sum += HorizontalDistance(path.corners[i - 1], path.corners[i]);
            return sum;
        }

        public bool FindNearestLane(Vector3 position, Vector3 forward, out int edgeId, out int waypointIndex)
        {
            edgeId = -1;
            waypointIndex = 0;
            if (!HasGraph) return false;

            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.forward;
            else
                forward.Normalize();

            float bestScore = float.MaxValue;
            for (int e = 0; e < edges.Count; e++)
            {
                Edge edge = edges[e];
                if (edge.laneWaypoints == null || edge.laneWaypoints.Count == 0) continue;

                Vector3 dir = GetEdgeDirection(edge);
                float alignment = Vector3.Dot(dir, forward);
                if (alignment < -0.15f) continue;

                for (int w = 0; w < edge.laneWaypoints.Count; w++)
                {
                    float dist = HorizontalDistance(position, edge.laneWaypoints[w]);
                    float score = dist - alignment * 4f;
                    if (score >= bestScore) continue;
                    bestScore = score;
                    edgeId = e;
                    waypointIndex = w;
                }
            }

            if (edgeId < 0)
            {
                for (int e = 0; e < edges.Count; e++)
                {
                    Edge edge = edges[e];
                    if (edge.laneWaypoints == null) continue;
                    for (int w = 0; w < edge.laneWaypoints.Count; w++)
                    {
                        float dist = HorizontalDistance(position, edge.laneWaypoints[w]);
                        if (dist >= bestScore) continue;
                        bestScore = dist;
                        edgeId = e;
                        waypointIndex = w;
                    }
                }
            }

            return edgeId >= 0;
        }

        public bool TryGetWaypoint(int edgeId, int waypointIndex, out Vector3 waypoint)
        {
            waypoint = default;
            if (!IsValidEdge(edgeId)) return false;
            Edge edge = edges[edgeId];
            if (edge.laneWaypoints == null || waypointIndex < 0 || waypointIndex >= edge.laneWaypoints.Count)
                return false;
            waypoint = edge.laneWaypoints[waypointIndex];
            return true;
        }

        public bool IsLastWaypoint(int edgeId, int waypointIndex)
        {
            if (!IsValidEdge(edgeId)) return true;
            return waypointIndex >= edges[edgeId].laneWaypoints.Count - 1;
        }

        public int PickNextEdge(int currentEdgeId, System.Random rng = null)
        {
            if (!IsValidEdge(currentEdgeId)) return -1;

            Edge current = edges[currentEdgeId];
            Node node = nodes[current.toNode];
            if (node.outgoingEdgeIds == null || node.outgoingEdgeIds.Count == 0)
                return -1;

            Vector3 incoming = GetEdgeDirection(current);
            var candidates = new List<(int id, float weight)>(node.outgoingEdgeIds.Count);

            for (int i = 0; i < node.outgoingEdgeIds.Count; i++)
            {
                int outId = node.outgoingEdgeIds[i];
                if (!IsValidEdge(outId)) continue;

                Edge next = edges[outId];
                bool isUTurn = next.toNode == current.fromNode;
                Vector3 outDir = GetEdgeDirection(next);
                float straight = Mathf.Clamp01(Vector3.Dot(incoming, outDir));
                float weight = 0.35f + straight * straight * 2.5f;
                if (isUTurn)
                    weight *= 0.08f;

                if (weight > 0.001f)
                    candidates.Add((outId, weight));
            }

            if (candidates.Count == 0)
                return node.outgoingEdgeIds[0];

            float total = 0f;
            for (int i = 0; i < candidates.Count; i++)
                total += candidates[i].weight;

            float roll = (rng != null ? (float)rng.NextDouble() : UnityEngine.Random.value) * total;
            float acc = 0f;
            for (int i = 0; i < candidates.Count; i++)
            {
                acc += candidates[i].weight;
                if (roll <= acc)
                    return candidates[i].id;
            }

            return candidates[candidates.Count - 1].id;
        }

        public Vector3 GetEdgeDirection(Edge edge)
        {
            if (edge == null) return Vector3.forward;
            if (edge.laneWaypoints != null && edge.laneWaypoints.Count >= 2)
            {
                Vector3 d = edge.laneWaypoints[edge.laneWaypoints.Count - 1] - edge.laneWaypoints[0];
                d.y = 0f;
                if (d.sqrMagnitude > 0.0001f)
                    return d.normalized;
            }

            Vector3 from = nodes[edge.fromNode].position;
            Vector3 to = nodes[edge.toNode].position;
            Vector3 dir = to - from;
            dir.y = 0f;
            return dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.forward;
        }

        private void CreateDirectedEdge(int from, int to)
        {
            Vector3 start = nodes[from].position;
            Vector3 end = nodes[to].position;
            Vector3 delta = end - start;
            delta.y = 0f;
            float length = delta.magnitude;
            if (length < 0.1f) return;

            Vector3 forward = delta / length;
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);

            var edge = new Edge
            {
                fromNode = from,
                toNode = to,
                laneOffset = laneOffset,
                length = length,
                laneWaypoints = new List<Vector3>(8)
            };

            int steps = Mathf.Max(2, Mathf.CeilToInt(length / Mathf.Max(2f, waypointSpacing)) + 1);
            for (int s = 0; s < steps; s++)
            {
                float t = s / (float)(steps - 1);
                float padT = Mathf.Lerp(0.08f, 0.92f, t);
                Vector3 center = Vector3.Lerp(start, end, padT);
                // Mild fade near junctions so turns don't cut the curb (keep full lane width on straight).
                float fade = 1f;
                if (padT < 0.12f) fade = Mathf.InverseLerp(0f, 0.12f, padT);
                else if (padT > 0.88f) fade = Mathf.InverseLerp(1f, 0.88f, padT);

                // Fit offset to NavMesh, but keep a golden band (~70–100% of desired) so lanes
                // don't collapse to the center line when SamplePosition is slightly strict.
                float desired = laneOffset * fade;
                float fitted = FitLaneOffsetToNavMesh(center, right, desired);
                fitted = Mathf.Clamp(fitted, desired * 0.7f, desired);

                Vector3 lane = center + right * fitted;
                // Only borrow Y from NavMesh — never snap XZ (that pulled lanes into the center).
                if (NavMesh.SamplePosition(lane, out NavMeshHit hit, 1.1f, NavMesh.AllAreas))
                    lane.y = hit.position.y;

                edge.laneWaypoints.Add(lane);
            }

            int edgeId = edges.Count;
            edges.Add(edge);
            nodes[from].outgoingEdgeIds.Add(edgeId);
        }

        private static void CollectRoadSegments(Transform root, List<RoadSegment> results, float boundsInset)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                if (t == null || t == root) continue;
                if (!IsRoadPieceName(t.name)) continue;

                // Only the road prop root (skip nested mesh children under another Road* piece).
                if (t.parent != null && IsRoadPieceName(t.parent.name))
                    continue;

                if (!TryGetPieceWorldBounds(t, out Bounds bounds))
                    continue;

                // Pull bounds inward so curb/sidewalk fringe is not treated as road center.
                float inset = Mathf.Max(0.25f, boundsInset);
                Vector3 size = bounds.size;
                size.x = Mathf.Max(0.5f, size.x - inset * 2f);
                size.z = Mathf.Max(0.5f, size.z - inset * 2f);
                bounds = new Bounds(bounds.center, new Vector3(size.x, bounds.size.y, size.z));

                if (size.x < 0.5f && size.z < 0.5f) continue;

                Vector3 mid = bounds.center;

                // Oriented travel axis from local mesh elongation + rotation (handles E-W and N-S).
                if (!TryGetTravelAxis(t, out Vector3 axis, out float halfLength))
                {
                    if (size.x >= size.z)
                    {
                        halfLength = size.x * 0.5f;
                        axis = Vector3.right;
                    }
                    else
                    {
                        halfLength = size.z * 0.5f;
                        axis = Vector3.forward;
                    }
                }
                else
                {
                    // Clamp half-length to inset bounds.
                    halfLength = Mathf.Min(halfLength, Mathf.Max(size.x, size.z) * 0.5f);
                }

                Vector3 endA = mid - axis * halfLength;
                Vector3 endB = mid + axis * halfLength;
                endA.y = endB.y = mid.y;

                // Nearly square tiles (intersections): emit BOTH cardinal axes so crosses connect.
                float aspect = size.x >= size.z ? size.x / Mathf.Max(0.01f, size.z) : size.z / Mathf.Max(0.01f, size.x);
                if (aspect < 1.35f)
                {
                    // Clamp to NavMesh extent so one sidewalk-heavy side doesn't stretch nodes off asphalt.
                    float halfX = Mathf.Min(size.x * 0.45f, MeasureNavMeshExtent(mid, Vector3.right, size.x * 0.5f));
                    float halfZ = Mathf.Min(size.z * 0.45f, MeasureNavMeshExtent(mid, Vector3.forward, size.z * 0.5f));
                    halfX = Mathf.Max(halfX, 1.2f);
                    halfZ = Mathf.Max(halfZ, 1.2f);

                    if (halfX * 2f >= 1.25f)
                    {
                        results.Add(new RoadSegment
                        {
                            a = new Vector3(mid.x - halfX, mid.y, mid.z),
                            b = new Vector3(mid.x + halfX, mid.y, mid.z)
                        });
                    }

                    if (halfZ * 2f >= 1.25f)
                    {
                        results.Add(new RoadSegment
                        {
                            a = new Vector3(mid.x, mid.y, mid.z - halfZ),
                            b = new Vector3(mid.x, mid.y, mid.z + halfZ)
                        });
                    }

                    continue;
                }

                if (HorizontalDistance(endA, endB) >= 1.25f)
                    results.Add(new RoadSegment { a = endA, b = endB });
            }
        }

        private static bool TryGetPieceWorldBounds(Transform t, out Bounds bounds)
        {
            bounds = default;
            Renderer[] renderers = t.GetComponentsInChildren<Renderer>();
            if (renderers == null || renderers.Length == 0) return false;

            bool any = false;
            for (int r = 0; r < renderers.Length; r++)
            {
                Renderer ren = renderers[r];
                if (ren == null) continue;
                // Skip sidewalk/crosswalk meshes under the same prop hierarchy.
                if (IsSidewalkTransform(ren.transform))
                    continue;

                if (!any)
                {
                    bounds = ren.bounds;
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(ren.bounds);
                }
            }

            return any;
        }

        private static bool IsSidewalkTransform(Transform t)
        {
            while (t != null)
            {
                string n = t.name;
                if (n.IndexOf("Sidewalk", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (n.IndexOf("Crosswalk", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
                if (n.IndexOf("Curb", System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
                t = t.parent;
            }

            return false;
        }

        private static bool TryGetTravelAxis(Transform t, out Vector3 axis, out float halfLength)
        {
            axis = Vector3.forward;
            halfLength = 0f;

            MeshFilter[] filters = t.GetComponentsInChildren<MeshFilter>();
            Vector3 localSize = Vector3.zero;
            bool hasMesh = false;

            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Vector3 s = mf.sharedMesh.bounds.size;
                Vector3 lossy = mf.transform.lossyScale;
                s = new Vector3(Mathf.Abs(s.x * lossy.x), Mathf.Abs(s.y * lossy.y), Mathf.Abs(s.z * lossy.z));

                // Approximate local size in root piece space.
                Vector3 dirX = t.InverseTransformDirection(mf.transform.TransformDirection(Vector3.right));
                Vector3 dirZ = t.InverseTransformDirection(mf.transform.TransformDirection(Vector3.forward));
                dirX.y = 0f;
                dirZ.y = 0f;

                Vector3 contrib = Vector3.zero;
                contrib.x += Mathf.Abs(dirX.x) * s.x + Mathf.Abs(dirZ.x) * s.z;
                contrib.z += Mathf.Abs(dirX.z) * s.x + Mathf.Abs(dirZ.z) * s.z;

                if (!hasMesh)
                {
                    localSize = contrib;
                    hasMesh = true;
                }
                else
                {
                    localSize.x = Mathf.Max(localSize.x, contrib.x);
                    localSize.z = Mathf.Max(localSize.z, contrib.z);
                }
            }

            if (!hasMesh)
            {
                // Collider fallback.
                Collider col = t.GetComponentInChildren<Collider>();
                if (col == null) return false;
                Vector3 s = col.bounds.size;
                localSize = new Vector3(s.x, 0f, s.z);
            }

            if (localSize.x >= localSize.z)
            {
                axis = t.right;
                halfLength = localSize.x * 0.5f;
            }
            else
            {
                axis = t.forward;
                halfLength = localSize.z * 0.5f;
            }

            axis.y = 0f;
            if (axis.sqrMagnitude < 0.0001f)
                return false;

            axis.Normalize();
            halfLength = Mathf.Max(halfLength, 0.75f);
            return true;
        }

        private static bool IsRoadPieceName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (string.Equals(name, "Road", StringComparison.OrdinalIgnoreCase)) return false;
            if (name.StartsWith("RoadFoundation", StringComparison.OrdinalIgnoreCase)) return false;
            if (name.IndexOf("Sidewalk", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (name.IndexOf("Crosswalk", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (name.IndexOf("Split Line", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (name.IndexOf("Concrete Tile", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return name.StartsWith("Road", StringComparison.OrdinalIgnoreCase);
        }

        private bool IsValidEdge(int edgeId)
        {
            return edges != null && edgeId >= 0 && edgeId < edges.Count;
        }

        private static bool IsMostlyHorizontal(Vector3 a, Vector3 b)
        {
            return Mathf.Abs(a.x - b.x) >= Mathf.Abs(a.z - b.z);
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static float HorizontalDistanceSqr(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        private static bool IsOnNavMesh(Vector3 point, float sampleRadius)
        {
            // Looser acceptance: allow slightly larger drift so lane probes near asphalt edges still count.
            return NavMesh.SamplePosition(point, out NavMeshHit hit, sampleRadius, NavMesh.AllAreas)
                   && HorizontalDistance(point, hit.position) <= sampleRadius * 1.15f;
        }

        private static bool TrySnapToNavMesh(ref Vector3 point, float sampleRadius)
        {
            if (!NavMesh.SamplePosition(point, out NavMeshHit hit, sampleRadius, NavMesh.AllAreas))
                return false;
            point = hit.position;
            return true;
        }

        /// <summary>
        /// If an endpoint sits off the road mesh (sidewalk), walk it toward the other end until on NavMesh.
        /// </summary>
        private static Vector3 SnapEndpointOntoNavMesh(Vector3 endpoint, Vector3 otherEnd)
        {
            if (IsOnNavMesh(endpoint, 0.7f))
            {
                TrySnapToNavMesh(ref endpoint, 0.7f);
                return endpoint;
            }

            for (int step = 1; step <= 8; step++)
            {
                float t = step / 8f;
                Vector3 candidate = Vector3.Lerp(endpoint, otherEnd, t * 0.55f);
                if (!IsOnNavMesh(candidate, 0.85f)) continue;
                TrySnapToNavMesh(ref candidate, 0.85f);
                return candidate;
            }

            TrySnapToNavMesh(ref endpoint, 3f);
            return endpoint;
        }

        /// <summary>
        /// Largest right-hand offset that still lands on NavMesh (adapts to asymmetric road width).
        /// </summary>
        private float FitLaneOffsetToNavMesh(Vector3 center, Vector3 right, float desiredOffset)
        {
            return MeasureNavMeshExtent(center, right, desiredOffset);
        }

        /// <summary>
        /// How far from center along dir we can go while staying on NavMesh (min of +dir and uses single side).
        /// </summary>
        private static float MeasureNavMeshExtent(Vector3 center, Vector3 dir, float maxExtent)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f || maxExtent <= 0.05f) return 0f;
            dir.Normalize();

            Vector3 probe = center + dir * maxExtent;
            if (IsOnNavMesh(probe, 1.1f))
                return maxExtent;

            float lo = 0f;
            float hi = maxExtent;
            for (int i = 0; i < 7; i++)
            {
                float mid = (lo + hi) * 0.5f;
                probe = center + dir * mid;
                if (IsOnNavMesh(probe, 1.0f))
                    lo = mid;
                else
                    hi = mid;
            }

            return lo;
        }

        private static long PackUndirected(int a, int b)
        {
            int min = a < b ? a : b;
            int max = a < b ? b : a;
            return ((long)min << 32) | (uint)max;
        }

        private struct RoadSegment
        {
            public Vector3 a;
            public Vector3 b;
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            if (!drawGizmos || nodes == null || edges == null) return;
            DrawNetworkGizmos();
        }

        private void DrawNetworkGizmos()
        {
            Gizmos.color = new Color(0.2f, 0.75f, 1f, 0.9f);
            float nodeRadius = Mathf.Clamp(laneOffset * 0.22f, 0.45f, 1.1f);
            for (int i = 0; i < nodes.Count; i++)
                Gizmos.DrawSphere(nodes[i].position + Vector3.up * 0.4f, nodeRadius);

            for (int e = 0; e < edges.Count; e++)
            {
                Edge edge = edges[e];
                if (edge.laneWaypoints == null || edge.laneWaypoints.Count < 2) continue;

                bool horizontal = IsMostlyHorizontal(edge.laneWaypoints[0], edge.laneWaypoints[edge.laneWaypoints.Count - 1]);
                Gizmos.color = horizontal
                    ? new Color(1f, 0.55f, 0.15f, 0.9f)  // orange = E-W
                    : new Color(0.15f, 0.9f, 0.35f, 0.85f); // green = N-S

                for (int w = 0; w < edge.laneWaypoints.Count - 1; w++)
                {
                    Vector3 a = edge.laneWaypoints[w] + Vector3.up * 0.35f;
                    Vector3 b = edge.laneWaypoints[w + 1] + Vector3.up * 0.35f;
                    Gizmos.DrawLine(a, b);
                }
            }
        }
#endif
    }
}
