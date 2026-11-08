// Copaste — razvojni log gestova.
//
// Jedna linija po gestu (ne po frejmu): selekcija klikom i okvirom, hvatanje
// sa razlogom odbijanja, početak i kraj vuče sa pomakom, strelice, svaki
// transform undo zapis sa pozivaocem, undo, ulazak i izlazak iz modova.
// Pali se skrivenom opcijom VerboseLog; pre objave podrazumevano ide na false.

namespace Copaste
{
    using Unity.Entities;
    using Unity.Mathematics;

    public partial class CopasteToolSystem
    {
        private static bool DevLogOn => Mod.Settings != null && Mod.Settings.VerboseLog;

        private void Dev(string message)
        {
            if (DevLogOn)
            {
                Mod.Log.Info("Copaste[dev]: " + message);
            }
        }

        private string SelectionSummary()
        {
            return $"{m_Selected.Count} obj, {m_SelectedNodes.Count} nodes, {m_SelectedNetEdges.Count} edges, {m_SelectedLanes.Count} lanes, {m_SelectedSurfaces.Count} surf";
        }

        private static string P(float3 p) => $"({p.x:F1}, {p.z:F1})";

        private static string E(Entity e) => e == Entity.Null ? "none" : $"e{e.Index}";

        // Strelice: jedna linija na početku i jedna sa ukupnim pomakom na kraju.
        private bool m_DevNudgeActive;
        private float2 m_DevNudgeTotal;

        private void DevNudge(float3 delta, string where)
        {
            if (!DevLogOn)
            {
                return;
            }

            bool pressed = !delta.Equals(float3.zero);
            if (pressed && !m_DevNudgeActive)
            {
                m_DevNudgeActive = true;
                m_DevNudgeTotal = float2.zero;
                Dev($"nudge start in {where}, {SelectionSummary()}");
            }

            if (m_DevNudgeActive)
            {
                m_DevNudgeTotal += delta.xz;
                if (!pressed)
                {
                    m_DevNudgeActive = false;
                    Dev($"nudge end, total ({m_DevNudgeTotal.x:F2}, {m_DevNudgeTotal.y:F2})");
                }
            }
        }

        // Vuča: početak sa sastavom, kraj sa pomakom sidra.
        private float3 m_DevDragLast;

        private void DevDragBegin(float3 anchor, bool singleAlt)
        {
            m_DevDragLast = anchor;
            Dev($"drag begin at {P(anchor)} {(singleAlt ? "(ALT single)" : "")}: {m_MoveItems.Count} objects, {m_MoveSurfaceItems.Count} surf, {m_MoveLaneItems.Count} lanes, net={(m_NetMoveActive ? "yes" : "no")}, {SelectionSummary()}");
        }

        private void DevDragEnd()
        {
            float2 d = m_DevDragLast.xz - m_MoveStart.xz;
            Dev($"drag end, moved ({d.x:F2}, {d.y:F2})");
        }
    }
}
