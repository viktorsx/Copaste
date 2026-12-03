// Copaste — OGLEDALO kopije preko ose koja postoji na mapi.
//
// Tok: taster ili dugme naoruža biranje ose; klik na put uzima pravac te
// deonice u tački klika (čvor: pravac prve deonice koja ulazi u njega),
// klik na objekat uzima pravac u koji objekat gleda. Kopija se preslika
// preko te ose i pojavi se tačno sa druge strane, na preslikanom mestu
// izvora. Tu stoji dok se ne klikne da se spusti; pomeranje miša je
// otkači, pa dalje prati kursor kao svaka kopija. Iz selekcionog moda isto:
// prvo se selekcija kopira, pa sve isto.
//
// Sve u klipbordu je zapisano kao ofset od centra izvora, pa je ogledalo
// transformacija podataka klipborda, kao rotacija:
//  - propovi, drveće, dekali, zgrade: ofset se preslika, smer gledanja
//    takođe (model ostaje kakav jeste, nesimetričan prop promeni mesto i
//    smer);
//  - farbane površine: tačke obrisa se preslikaju, redosled se obrne da
//    obris zadrži orijentaciju;
//  - ograde i putevi: kriva se preslika I obrne joj se smer. Čisto ogledalo
//    zamenjuje levo i desno (petlja za vožnju levom stranom, ograda sa
//    stubovima na pogrešnoj strani); obrtanje smera to vrati, a leva/desna
//    nadogradnja i elevacija deonice posle oba preokreta ostaju na svojoj
//    strani. Indeksi čvorova se zamene.

namespace Copaste
{
    using System;
    using System.Collections.Generic;
    using Colossal.Entities;
    using Colossal.Mathematics;
    using Game.Simulation;
    using Unity.Entities;
    using Unity.Mathematics;
    using UnityEngine.InputSystem;

    public partial class CopasteToolSystem
    {
        public int CopySerial { get; private set; }

        // Centar izvora pri kopiranju (svetske koordinate): ogledalo stavlja
        // kopiju na njegovu sliku preko ose.
        private float3 m_ClipboardCentroid;

        private bool m_MirrorPickArmed;
        public bool MirrorPickArmed => m_MirrorPickArmed;

        // Klipbord nastao kopiranjem sa mape (ne iz blueprinta): zna gde mu je
        // izvor, pa Paste in place ima gde da legne.
        private bool m_ClipboardHasSource;
        public bool ClipboardHasSource => m_ClipboardHasSource && ClipboardCount > 0;

        // Paste in place: kopija legne tačno na mesto izvora (precizno
        // dupliranje, posle se pomera strelicama). Isti mehanizam zakucanog
        // sidra kao kod ogledala.
        public void TriggerPasteInPlace()
        {
            if (!ToolIsActive || !ClipboardHasSource || m_Mode == Mode.Relocate)
            {
                return;
            }

            if (m_Mode == Mode.Select)
            {
                EnterPasteMode();
            }
            else
            {
                // Već u paste modu: ono što je ovog frejma uhvaćeno uz kursor
                // ne sme da ostane i važi za kopiju na mestu izvora.
                m_SnapEngaged = false;
                ClearNetEndSnapFrame();
            }

            TerrainHeightData heightData = m_TerrainSystem.GetHeightData();
            float3 anchor = m_ClipboardCentroid;
            anchor.y = TerrainUtils.SampleHeight(ref heightData, anchor);
            m_PasteAnchorLocked = true;
            m_PasteAnchorPinned = true;
            m_PasteAnchorLock = anchor;
            m_PasteAnchorLockMouse = Mouse.current != null ? (float2)Mouse.current.position.ReadValue() : float2.zero;
            m_PasteDirty = true;
            Dev($"paste in place pinned at {P(anchor)}");
        }

        // Kopija "zakucana" na preslikano mesto dok se ne klikne ili pomeri miš.
        private bool m_PasteAnchorLocked;
        private float3 m_PasteAnchorLock;
        private float2 m_PasteAnchorLockMouse;
        private const float kAnchorLockReleasePixels = 40f;

        // Paste in place: miš NE pušta sidro. Kopija stoji na izvoru i pomera
        // se samo strelicama (fino detaljisanje); klik je stampa i kraj.
        private bool m_PasteAnchorPinned;

        private void ArmMirrorPick()
        {
            bool canArm = m_Mode == Mode.Paste
                ? ClipboardCount > 0
                : m_Mode == Mode.Select && CopyableSelectedCount > 0;
            m_MirrorPickArmed = !m_MirrorPickArmed && canArm;
            if (m_MirrorPickArmed)
            {
                m_HeightPickArmed = false;
                m_AlignPickArmed = false;
                m_AnglePickArmed = false;
            }
        }

        // Dugme panela i taster: naoruža biranje ose (ne pravi ECB).
        public void TriggerMirror()
        {
            if (ToolIsActive && (m_Mode == Mode.Paste || m_Mode == Mode.Select))
            {
                ArmMirrorPick();
            }
        }

        // Osa ogledala iz onoga što je kliknuto: tačka + pravac u xz.
        private bool TryGetMirrorAxis(Entity hitEntity, float3 hitPosition, out float2 point, out float2 direction)
        {
            point = hitPosition.xz;
            direction = default;

            if (hitEntity != Entity.Null &&
                EntityManager.TryGetComponent(hitEntity, out Game.Objects.Transform transform))
            {
                float3 forward = math.mul(transform.m_Rotation, new float3(0f, 0f, 1f));
                point = transform.m_Position.xz;
                direction = math.normalizesafe(forward.xz, new float2(0f, 1f));
                return true;
            }

            if (TryPickNetAt(hitPosition, out Entity node, out Entity edge, respectChips: false))
            {
                if (edge != Entity.Null && EntityManager.TryGetComponent(edge, out Game.Net.Curve curve))
                {
                    MathUtils.Distance(curve.m_Bezier, hitPosition, out float t);
                    point = MathUtils.Position(curve.m_Bezier, t).xz;
                    direction = math.normalizesafe(MathUtils.Tangent(curve.m_Bezier, t).xz, new float2(0f, 1f));
                    return true;
                }

                if (node != Entity.Null &&
                    EntityManager.TryGetComponent(node, out Game.Net.Node nodeData) &&
                    EntityManager.TryGetBuffer(node, true, out DynamicBuffer<Game.Net.ConnectedEdge> connected))
                {
                    for (int i = 0; i < connected.Length; i++)
                    {
                        Entity e = connected[i].m_Edge;
                        if (!EntityManager.TryGetComponent(e, out Game.Net.Edge edgeData) ||
                            !EntityManager.TryGetComponent(e, out Game.Net.Curve edgeCurve))
                        {
                            continue;
                        }

                        float3 tangent = edgeData.m_Start == node
                            ? MathUtils.StartTangent(edgeCurve.m_Bezier)
                            : MathUtils.EndTangent(edgeCurve.m_Bezier);
                        point = nodeData.m_Position.xz;
                        direction = math.normalizesafe(tangent.xz, new float2(0f, 1f));
                        return true;
                    }
                }
            }

            return false;
        }

        // Klik dok je biranje ose naoružano. Vraća true ako je klik potrošen.
        private bool TryPerformMirrorPick(Entity hitEntity, float3 hitPosition)
        {
            if (!m_MirrorPickArmed)
            {
                return false;
            }

            if (!TryGetMirrorAxis(hitEntity, hitPosition, out float2 axisPoint, out float2 axisDirection))
            {
                // Klik u prazno: ostaje naoružano, korisnik bira dalje.
                return true;
            }

            m_MirrorPickArmed = false;

            if (m_Mode == Mode.Select)
            {
                if (CopyableSelectedCount == 0)
                {
                    return true;
                }

                CopySelection();
                CopySerial++;
                if (ClipboardCount == 0)
                {
                    return true;
                }
            }
            else if (ClipboardCount == 0)
            {
                return true;
            }

            float2 n = math.normalize(new float2(-axisDirection.y, axisDirection.x));
            MirrorClipboard(n);

            if (!m_ClipboardHasSource)
            {
                // Blueprint nema izvor na mapi: kopija ostaje na kursoru.
                if (m_Mode == Mode.Select)
                {
                    EnterPasteMode();
                }

                m_PasteDirty = true;
                return true;
            }

            // Slika centra izvora preko ose: tu kopija i stoji.
            float2 c = m_ClipboardCentroid.xz;
            float2 mirroredCentroid = c - (2f * math.dot(c - axisPoint, n) * n);
            TerrainHeightData heightData = m_TerrainSystem.GetHeightData();
            float3 anchor = new float3(mirroredCentroid.x, 0f, mirroredCentroid.y);
            anchor.y = TerrainUtils.SampleHeight(ref heightData, anchor);

            if (m_Mode == Mode.Select)
            {
                EnterPasteMode();
            }

            m_PasteAnchorLocked = true;
            m_PasteAnchorPinned = false;
            m_PasteAnchorLock = anchor;
            m_PasteAnchorLockMouse = Mouse.current != null ? (float2)Mouse.current.position.ReadValue() : float2.zero;
            m_PasteDirty = true;
            Mod.Log.Info($"Copaste: mirror across axis at ({axisPoint.x:F1}, {axisPoint.y:F1}) dir ({axisDirection.x:F2}, {axisDirection.y:F2}), copy placed at ({anchor.x:F1}, {anchor.z:F1})");
            return true;
        }

        // U paste petlji: dok je sidro zakucano, kopija stoji na preslikanom
        // mestu; pomeranje miša preko praga ga pušta.
        private float3 ApplyPasteAnchorLock(float3 anchor, bool pasteHit)
        {
            if (!m_PasteAnchorLocked)
            {
                return anchor;
            }

            if (m_PasteAnchorPinned)
            {
                float3 nudge = GetNudgeDelta();
                DevNudge(nudge, "paste in place");
                if (!nudge.Equals(float3.zero))
                {
                    TerrainHeightData heightData = m_TerrainSystem.GetHeightData();
                    m_PasteAnchorLock.x += nudge.x;
                    m_PasteAnchorLock.z += nudge.z;
                    m_PasteAnchorLock.y = TerrainUtils.SampleHeight(ref heightData, m_PasteAnchorLock);
                    m_PasteDirty = true;
                }

                return m_PasteAnchorLock;
            }

            float2 mouse = Mouse.current != null ? (float2)Mouse.current.position.ReadValue() : m_PasteAnchorLockMouse;

            // Dok je kursor nad panelom ili van mape nema pogotka: put miša
            // se ne broji (dugme u panelu je daleko od mape), a puštanje bez
            // pogotka bi ghost poslalo u nulu sveta.
            if (!pasteHit)
            {
                m_PasteAnchorLockMouse = mouse;
                return m_PasteAnchorLock;
            }

            if (math.distance(mouse, m_PasteAnchorLockMouse) > kAnchorLockReleasePixels)
            {
                m_PasteAnchorLocked = false;
                return anchor;
            }

            return m_PasteAnchorLock;
        }

        private void ResetMirrorPick()
        {
            m_MirrorPickArmed = false;
            m_PasteAnchorLocked = false;
            m_PasteAnchorPinned = false;
        }

        private static float2 Reflect(float2 v, float2 n)
        {
            return v - (2f * math.dot(v, n) * n);
        }

        private static quaternion ReflectYaw(quaternion rotation, float2 n)
        {
            float3 forward = math.mul(rotation, new float3(0f, 0f, 1f));
            float2 mirrored = Reflect(forward.xz, n);
            if (math.lengthsq(mirrored) < 1e-6f)
            {
                return rotation;
            }

            float oldYaw = math.atan2(forward.x, forward.z);
            float newYaw = math.atan2(mirrored.x, mirrored.y);
            float delta = newYaw - oldYaw;
            return math.normalize(math.mul(quaternion.RotateY(delta), rotation));
        }

        // Preslikavanje podataka klipborda preko ose kroz centar izvora sa
        // normalom n (xz).
        private void MirrorClipboard(float2 n)
        {
            if (ClipboardCount == 0)
            {
                return;
            }

            for (int i = 0; i < m_Clipboard.Count; i++)
            {
                ClipboardItem item = m_Clipboard[i];
                float2 xz = Reflect(item.m_Offset.xz, n);
                item.m_Offset = new float3(xz.x, item.m_Offset.y, xz.y);
                item.m_Rotation = ReflectYaw(item.m_Rotation, n);
                m_Clipboard[i] = item;
            }

            foreach (AreaClipboardItem area in m_ClipboardAreas)
            {
                if (area.m_NodeOffsets == null)
                {
                    continue;
                }

                for (int k = 0; k < area.m_NodeOffsets.Length; k++)
                {
                    area.m_NodeOffsets[k] = Reflect(area.m_NodeOffsets[k], n);
                }

                Array.Reverse(area.m_NodeOffsets);
            }

            foreach (LaneClipboardItem lane in m_ClipboardLanes)
            {
                if (lane.m_CurveOffsets == null)
                {
                    continue;
                }

                for (int k = 0; k < lane.m_CurveOffsets.Length; k++)
                {
                    lane.m_CurveOffsets[k] = Reflect(lane.m_CurveOffsets[k], n);
                }

                Array.Reverse(lane.m_CurveOffsets);
                if (lane.m_HeightOffsets != null)
                {
                    Array.Reverse(lane.m_HeightOffsets);
                }
            }

            for (int i = 0; i < m_ClipboardNetNodeOffsets.Count; i++)
            {
                m_ClipboardNetNodeOffsets[i] = Reflect(m_ClipboardNetNodeOffsets[i], n);
            }

            for (int i = 0; i < m_ClipboardNetEdges.Count; i++)
            {
                NetEdgeClipboardItem edge = m_ClipboardNetEdges[i];
                if (edge.m_CurveOffsets != null)
                {
                    for (int k = 0; k < edge.m_CurveOffsets.Length; k++)
                    {
                        edge.m_CurveOffsets[k] = Reflect(edge.m_CurveOffsets[k], n);
                    }

                    Array.Reverse(edge.m_CurveOffsets);
                }

                if (edge.m_HeightOffsets != null)
                {
                    Array.Reverse(edge.m_HeightOffsets);
                }

                int start = edge.m_StartNodeIndex;
                edge.m_StartNodeIndex = edge.m_EndNodeIndex;
                edge.m_EndNodeIndex = start;
                m_ClipboardNetEdges[i] = edge;
            }

            m_PasteDirty = true;
            ResetNetEndSnap();
            Mod.Log.Info($"Copaste: clipboard mirrored ({m_Clipboard.Count} objects, {m_ClipboardAreas.Count} surfaces, {m_ClipboardLanes.Count} fences, {m_ClipboardNetEdges.Count} road segments)");
        }

        // Posle svakog kopiranja: brojač za panel ("Copied N"), kratak
        // bljesak označenih, zvuk igre, i po želji odmah paste mod da kopija
        // bude na kursoru bez dodatnog koraka.
        private void AfterCopy()
        {
            if (ClipboardCount == 0)
            {
                return;
            }

            CopySerial++;
            m_CopyFlashUntil = UnityEngine.Time.realtimeSinceStartup + kCopyFlashSeconds;
            if (!m_SoundQuery.IsEmptyIgnoreFilter)
            {
                m_AudioManager.PlayUISound(m_SoundQuery.GetSingleton<Game.Prefabs.ToolUXSoundSettingsData>().m_SelectEntitySound);
            }

            if (Mod.Settings != null && Mod.Settings.PreviewAfterCopy && m_Mode == Mode.Select && !m_HandleDragging)
            {
                EnterPasteMode();
            }
        }

        private const float kCopyFlashSeconds = 0.6f;
        private float m_CopyFlashUntil = -1f;
        private bool CopyFlashActive => UnityEngine.Time.realtimeSinceStartup < m_CopyFlashUntil;
    }
}
