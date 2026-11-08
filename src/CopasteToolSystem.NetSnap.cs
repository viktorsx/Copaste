// Copaste — hvatanje KRAJEVA nalepljenog puta za postojeću mrežu (paste mod).
//
// Nalepljene deonice se međusobno vare preko tabele čvorova klipborda, ali se
// kraj kopije nikad ne zakači za postojeći čvor: igra čvor traži po bitski
// istoj poziciji, a postojeći čvor nikad nije na njoj. Igrin alat za puteve
// to rešava tako što kraj kursa nosi POSTOJEĆI entitet (CoursePos.m_Entity),
// pa se čvor ponovo koristi umesto da se pravi nov. Ovde isto, u dva koraka:
//  1. pomeranje grupe: otvoren kraj kopije (čvor koji ima tačno jednu
//     deonicu u klipbordu) koji je unutar dometa postojećeg čvora povlači
//     celu grupu tako da kraj legne tačno na čvor (isti model kao road snap
//     zgrada: ghost skoči, overlay pokaže gde);
//  2. kačenje: taj kraj kursa dobija m_Entity = postojeći čvor, pa igra
//     spoj napravi kroz svoj cevovod (Temp čvor na originalu, regeneracija
//     suseda, konverzija pri Apply).
// Domet je igrin: pola širine naše deonice + pola širine deonice čvora + 8 m.
// Kriva kopije se ne dira; tačka čvora ide samo u CoursePos (pravilo iz
// docs/networks.md). Sredina deonice i visinski prag su svesno van prve verzije.

namespace Copaste
{
    using System.Collections.Generic;
    using Colossal.Collections;
    using Colossal.Entities;
    using Colossal.Mathematics;
    using Game.Common;
    using Game.Prefabs;
    using Game.Simulation;
    using Unity.Collections;
    using Unity.Entities;
    using Unity.Jobs;
    using Unity.Mathematics;

    public partial class CopasteToolSystem
    {
        // Igrin PlaceableNetData.m_SnapDistance (NearbyGeometry): 8 m preko
        // zbira poluširina.
        private const float kNetEndSnapExtra = 8f;

        // Kraj koji posle pomeranja grupe padne ovoliko blizu nekog čvora
        // takođe se kači (drugi kraj kopije koji "slučajno" legne na čvor).
        private const float kNetEndAttachTolerance = 0.75f;

        // Širina kad prefab nema NetGeometryData (staze bez geometrije).
        private const float kNetEndDefaultHalfWidth = 4f;

        private readonly List<int> m_OpenEndNodeIndices = new List<int>();
        private readonly Dictionary<int, Entity> m_NetEndAttach = new Dictionary<int, Entity>();

        // Postojeći čvorovi na koje se poslednji stamp zakačio: post-paste
        // prolaz im ne sme vratiti nadogradnje ni markere iz klipborda
        // (semafor ili kružni tok kopije ne ide na tuđu raskrsnicu).
        private readonly HashSet<Entity> m_StampAttachedNodes = new HashSet<Entity>();
        private bool m_NetEndSnapEngaged;
        private float3 m_NetEndSnapPoint;

        // Uhvaćen par (indeks kraja, čvor) se drži dok je kraj u dometu, bez
        // nove pretrage: igrin preview sakrije postojeći čvor čim se kurs
        // zakači za njega, pa bi pretraga po stablu sledećeg frejma mogla da
        // ga ne vidi, hvatanje bi se otpustilo i grupa bi skakala.
        private Entity m_NetEndStickyNode = Entity.Null;
        private int m_NetEndStickyIndex = -1;
        private const float kNetEndStickyMargin = 4f;

        // Dijagnostika: jedna linija po promeni stanja hvatanja.
        private string m_NetEndSnapDiag;

        private bool NetEndSnapEngaged => m_NetEndSnapEngaged;

        private static bool RoadEndSnapEnabled => Mod.Settings != null && Mod.Settings.RoadEndSnapPaste;

        // Ulaz u paste mod i svaka promena klipborda: popis otvorenih krajeva.
        // Otvoren kraj = indeks čvora na koji se poziva tačno jedna deonica.
        private void ResetNetEndSnap()
        {
            m_OpenEndNodeIndices.Clear();
            m_OpenEndPrefabs.Clear();
            m_NetEndMissAnchor = new float2(float.NaN, float.NaN);
            m_NetEndAttach.Clear();
            m_NetEndSnapEngaged = false;
            m_NetEndStickyNode = Entity.Null;
            m_NetEndStickyIndex = -1;
            m_NetEndSnapDiag = null;
            if (m_ClipboardNetEdges.Count == 0)
            {
                return;
            }

            Dictionary<int, int> references = new Dictionary<int, int>();
            foreach (NetEdgeClipboardItem item in m_ClipboardNetEdges)
            {
                CountNodeReference(references, item.m_StartNodeIndex);
                CountNodeReference(references, item.m_EndNodeIndex);
            }

            foreach (KeyValuePair<int, int> pair in references)
            {
                if (pair.Value == 1)
                {
                    m_OpenEndNodeIndices.Add(pair.Key);
                }
            }
        }

        // Frejm bez pretrage (zakucano sidro): ništa se ne kači, ništa ne drži.
        private void ClearNetEndSnapFrame()
        {
            m_NetEndAttach.Clear();
            m_NetEndSnapEngaged = false;
            m_NetEndStickyNode = Entity.Null;
            m_NetEndStickyIndex = -1;
        }

        private static void CountNodeReference(Dictionary<int, int> references, int index)
        {
            if (index < 0)
            {
                return;
            }

            references.TryGetValue(index, out int count);
            references[index] = count + 1;
        }

        // Prefab deonice koja završava u datom čvoru klipborda (za širinu i
        // proveru slojeva).
        private readonly Dictionary<int, Entity> m_OpenEndPrefabs = new Dictionary<int, Entity>();

        private bool TryGetOpenEndPrefab(int nodeIndex, out Entity prefab)
        {
            if (!m_OpenEndPrefabs.TryGetValue(nodeIndex, out prefab))
            {
                foreach (NetEdgeClipboardItem item in m_ClipboardNetEdges)
                {
                    if (item.m_StartNodeIndex == nodeIndex || item.m_EndNodeIndex == nodeIndex)
                    {
                        prefab = item.m_Prefab;
                        break;
                    }
                }

                m_OpenEndPrefabs[nodeIndex] = prefab;
            }

            return prefab != Entity.Null && EntityManager.Exists(prefab);
        }

        // Sidro iz poslednje pretrage bez pogotka: dok se ne pomeri, nema
        // ponovne pretrage stabla po svakom otvorenom kraju.
        private float2 m_NetEndMissAnchor = new float2(float.NaN, float.NaN);

        private float GetNetHalfWidth(Entity prefab)
        {
            if (EntityManager.TryGetComponent(prefab, out NetGeometryData geometry) && geometry.m_DefaultWidth > 0f)
            {
                return geometry.m_DefaultWidth * 0.5f;
            }

            return kNetEndDefaultHalfWidth;
        }

        // Slojevi se moraju poklapati kao i kod igrinog alata: put na put,
        // staza na stazu, šina na šinu.
        private bool CanAttachNetEnd(Entity edgePrefab, Entity node)
        {
            return EntityManager.TryGetComponent(edgePrefab, out NetData edgeNet) &&
                EntityManager.TryGetComponent(node, out PrefabRef nodePrefab) &&
                EntityManager.TryGetComponent(nodePrefab.m_Prefab, out NetData nodeNet) &&
                Game.Net.NetUtils.CanConnect(nodeNet, edgeNet);
        }

        // Najbliži postojeći čvor na koji dati kraj sme da se zakači, unutar
        // zadatog dometa (ili igrinog dometa kad je maxDistance <= 0).
        private bool TryFindNetEndTarget(float2 endXZ, Entity edgePrefab, float maxDistance, out Entity node, out float3 nodePosition, out float distance)
        {
            node = Entity.Null;
            nodePosition = default;
            distance = float.MaxValue;

            if (m_NetSearchSystem == null)
            {
                m_NetSearchSystem = World.GetOrCreateSystemManaged<Game.Net.SearchSystem>();
            }

            float edgeHalfWidth = GetNetHalfWidth(edgePrefab);

            // Pretraga ide šire od dometa (širina čvora nije poznata unapred),
            // tačan domet se proverava po kandidatu.
            float searchRadius = maxDistance > 0f ? maxDistance : edgeHalfWidth + kNetEndSnapExtra + 16f;
            float3 center = new float3(endXZ.x, 0f, endXZ.y);
            NativeQuadTree<Entity, QuadTreeBoundsXZ> tree = m_NetSearchSystem.GetNetSearchTree(true, out JobHandle dependencies);
            dependencies.Complete();

            RoadIterator iterator = new RoadIterator
            {
                m_Bounds = new Bounds3(
                    center - new float3(searchRadius, 2000f, searchRadius),
                    center + new float3(searchRadius, 2000f, searchRadius)),
                m_Results = new NativeList<Entity>(32, Allocator.Temp),
            };
            tree.Iterate(ref iterator, 0);

            for (int i = 0; i < iterator.m_Results.Length; i++)
            {
                Entity candidate = iterator.m_Results[i];
                if (!EntityManager.TryGetComponent(candidate, out Game.Net.Node nodeData) ||
                    !IsSelectableNetNode(candidate) ||
                    !MatchesUndergroundMode(nodeData.m_Position) ||
                    !CanAttachNetEnd(edgePrefab, candidate))
                {
                    continue;
                }

                float d = math.distance(nodeData.m_Position.xz, endXZ);
                float limit = maxDistance > 0f
                    ? maxDistance
                    : edgeHalfWidth + GetNetHalfWidth(GetPrefabOf(candidate)) + kNetEndSnapExtra;
                if (d >= limit || d >= distance)
                {
                    continue;
                }

                distance = d;
                node = candidate;
                nodePosition = nodeData.m_Position;
            }

            iterator.m_Results.Dispose();
            return node != Entity.Null;
        }

        private Entity GetPrefabOf(Entity entity)
        {
            return EntityManager.TryGetComponent(entity, out PrefabRef prefabRef) ? prefabRef.m_Prefab : Entity.Null;
        }

        // Poziva se u paste petlji posle road snapa za zgrade. Vraća pomereno
        // sidro i puni m_NetEndAttach za CreateNetworkDefinitions.
        private float3 ApplyNetEndSnap(float3 anchor)
        {
            m_NetEndSnapEngaged = false;
            m_NetEndAttach.Clear();
            if (!RoadEndSnapEnabled || RoadSnapEngaged || m_OpenEndNodeIndices.Count == 0)
            {
                return anchor;
            }

            int bestIndex = -1;
            Entity bestNode = Entity.Null;
            float3 bestNodePosition = default;
            float bestDistance = float.MaxValue;

            // Prvo lepljivi par iz prošlog frejma, direktno preko entiteta.
            if (m_NetEndStickyNode != Entity.Null)
            {
                bool keep = false;
                if (m_NetEndStickyIndex >= 0 && m_NetEndStickyIndex < ClipboardNetNodeCount &&
                    EntityManager.TryGetComponent(m_NetEndStickyNode, out Game.Net.Node stickyNode) &&
                    !EntityManager.HasComponent<Deleted>(m_NetEndStickyNode) &&
                    TryGetOpenEndPrefab(m_NetEndStickyIndex, out Entity stickyPrefab))
                {
                    float2 stickyEnd = anchor.xz + m_ClipboardNetNodeOffsets[m_NetEndStickyIndex];
                    float limit = GetNetHalfWidth(stickyPrefab) + GetNetHalfWidth(GetPrefabOf(m_NetEndStickyNode)) +
                        kNetEndSnapExtra + kNetEndStickyMargin;
                    float d = math.distance(stickyNode.m_Position.xz, stickyEnd);
                    if (d < limit)
                    {
                        keep = true;
                        bestIndex = m_NetEndStickyIndex;
                        bestNode = m_NetEndStickyNode;
                        bestNodePosition = stickyNode.m_Position;
                        bestDistance = d;
                    }
                }

                if (!keep)
                {
                    m_NetEndStickyNode = Entity.Null;
                    m_NetEndStickyIndex = -1;
                }
            }

            if (bestIndex < 0 && anchor.xz.Equals(m_NetEndMissAnchor))
            {
                return anchor;
            }

            if (bestIndex < 0)
            {
                foreach (int index in m_OpenEndNodeIndices)
                {
                    if (index >= ClipboardNetNodeCount || !TryGetOpenEndPrefab(index, out Entity edgePrefab))
                    {
                        continue;
                    }

                    float2 endXZ = anchor.xz + m_ClipboardNetNodeOffsets[index];
                    if (TryFindNetEndTarget(endXZ, edgePrefab, 0f, out Entity node, out float3 nodePosition, out float distance) &&
                        distance < bestDistance)
                    {
                        bestDistance = distance;
                        bestIndex = index;
                        bestNode = node;
                        bestNodePosition = nodePosition;
                    }
                }
            }

            if (bestIndex < 0)
            {
                m_NetEndMissAnchor = anchor.xz;
                LogNetEndSnapState("released");
                return anchor;
            }

            m_NetEndMissAnchor = new float2(float.NaN, float.NaN);
            m_NetEndStickyNode = bestNode;
            m_NetEndStickyIndex = bestIndex;

            // Sidro se računa SAMO iz čvora i ofseta, bez kursora: ista
            // vrednost svakog frejma dok drži isti čvor, pa paste petlja ne
            // pravi ghost iznova (sidro ulazi u poređenje m_LastAnchor).
            float3 snapped = anchor;
            snapped.xz = bestNodePosition.xz - m_ClipboardNetNodeOffsets[bestIndex];
            TerrainHeightData heightData = m_TerrainSystem.GetHeightData();
            snapped.y = TerrainUtils.SampleHeight(ref heightData, snapped);

            m_NetEndSnapEngaged = true;
            m_NetEndSnapPoint = bestNodePosition;
            m_NetEndAttach[bestIndex] = bestNode;
            LogNetEndSnapState($"engaged end#{bestIndex} -> node e{bestNode.Index}");

            // Ostali otvoreni krajevi: kače se samo ako su posle pomeranja
            // praktično na nekom čvoru.
            foreach (int index in m_OpenEndNodeIndices)
            {
                if (index == bestIndex || index >= ClipboardNetNodeCount || !TryGetOpenEndPrefab(index, out Entity edgePrefab))
                {
                    continue;
                }

                float2 endXZ = snapped.xz + m_ClipboardNetNodeOffsets[index];
                if (TryFindNetEndTarget(endXZ, edgePrefab, kNetEndAttachTolerance, out Entity node, out float3 _, out float _) &&
                    node != bestNode)
                {
                    m_NetEndAttach[index] = node;
                }
            }

            return snapped;
        }

        private void LogNetEndSnapState(string state)
        {
            if (state == m_NetEndSnapDiag)
            {
                return;
            }

            m_NetEndSnapDiag = state;
            Mod.Log.Info($"Copaste: net end snap {state}");
        }

        // Klik u paste modu: zapamti na šta se ovaj stamp zakačio. Paste
        // petlja m_NetEndAttach puni iznova svakog frejma, a post-paste
        // prolaz traje još desetak frejmova.
        private void SnapshotNetEndAttachForStamp()
        {
            m_StampAttachedNodes.Clear();
            foreach (Entity node in m_NetEndAttach.Values)
            {
                m_StampAttachedNodes.Add(node);
            }

            if (!DevLogOn)
            {
                return;
            }

            foreach (System.Collections.Generic.KeyValuePair<int, Entity> pair in m_NetEndAttach)
            {
                string nodeText = "gone";
                if (EntityManager.TryGetComponent(pair.Value, out Game.Net.Node nodeData))
                {
                    bool hasElevation = EntityManager.TryGetComponent(pair.Value, out Game.Net.Elevation nodeElevation);
                    int edges = EntityManager.TryGetBuffer(pair.Value, true, out DynamicBuffer<Game.Net.ConnectedEdge> connected) ? connected.Length : -1;
                    nodeText = $"pos ({nodeData.m_Position.x:F2}, {nodeData.m_Position.y:F2}, {nodeData.m_Position.z:F2}), elevation {(hasElevation ? $"({nodeElevation.m_Elevation.x:F2}, {nodeElevation.m_Elevation.y:F2})" : "none")}, {edges} edges";
                }

                string endText = "";
                foreach (PastedRecord record in m_LastPreview)
                {
                    if (!record.m_IsNetEdge)
                    {
                        continue;
                    }

                    if (record.m_StartNodeIndex == pair.Key)
                    {
                        endText += $" | curve start ({record.m_NetCurve.a.x:F2}, {record.m_NetCurve.a.y:F2}, {record.m_NetCurve.a.z:F2}) course start ({record.m_StartNodeWorld.x:F2}, {record.m_StartNodeWorld.y:F2}, {record.m_StartNodeWorld.z:F2})";
                    }

                    if (record.m_EndNodeIndex == pair.Key)
                    {
                        endText += $" | curve end ({record.m_NetCurve.d.x:F2}, {record.m_NetCurve.d.y:F2}, {record.m_NetCurve.d.z:F2}) course end ({record.m_EndNodeWorld.x:F2}, {record.m_EndNodeWorld.y:F2}, {record.m_EndNodeWorld.z:F2})";
                    }
                }

                Dev($"stamp attach end#{pair.Key} -> {E(pair.Value)}: {nodeText}{endText}");
            }
        }

        private bool IsStampAttachedNode(Entity node)
        {
            return m_StampAttachedNodes.Contains(node);
        }

        // Za CreateNetworkDefinitions: da li kraj sa ovim indeksom ide na
        // postojeći čvor, i gde taj čvor stoji.
        private bool TryGetNetEndAttach(int nodeIndex, out Entity node, out float3 position)
        {
            if (nodeIndex >= 0 &&
                m_NetEndAttach.TryGetValue(nodeIndex, out node) &&
                EntityManager.TryGetComponent(node, out Game.Net.Node nodeData))
            {
                position = nodeData.m_Position;
                return true;
            }

            node = Entity.Null;
            position = default;
            return false;
        }
    }
}
