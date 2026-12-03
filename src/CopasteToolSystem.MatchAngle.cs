// Copaste — poravnanje UGLA po uzoru i FINI korak visine.
//
// Match A radi kao Match H: dugme ili taster naoruža biranje, sledeći klik na
// objekat okrene svaki označeni objekat u mestu na ugao tog objekta (zgrada oko
// svog pivota, prop oko svoje ose). Putevi i ograde ostaju kakvi jesu. Jedan
// undo korak za ceo potez.
//
// Fini korak visine: Shift uz Raise/Lower. Tap pomera za 10 cm, držanje
// pomera sporo. Iste dve veze važe u selekciji i u paste pregledu, a dugmad
// panela uz Shift rade isti fini korak.

namespace Copaste
{
    using Colossal.Entities;
    using Colossal.Mathematics;
    using System.Collections.Generic;
    using Game.Common;
    using Game.Input;
    using Game.Rendering;
    using Unity.Entities;
    using Unity.Mathematics;

    public partial class CopasteToolSystem
    {
        private const float kFineHeightStep = 0.1f;
        private const float kFineHeightSpeed = 0.5f;

        private ProxyAction m_MatchAngleAction;
        private ProxyAction m_RaiseFineAction;
        private ProxyAction m_LowerFineAction;
        private bool m_AnglePickArmed;

        public bool AnglePickArmed => m_AnglePickArmed;

        // Nešto u selekciji što ume da se okrene u mestu: prop ili pokretna
        // zgrada. Putevi, ograde i površine ne ulaze.
        private bool SelectionHasRotatableObjects()
        {
            foreach (Entity entity in m_Selected)
            {
                if (!EntityManager.Exists(entity) ||
                    !EntityManager.HasComponent<Game.Objects.Transform>(entity))
                {
                    continue;
                }

                if (!IsBuilding(entity) || IsMovableBuilding(entity))
                {
                    return true;
                }
            }

            return false;
        }

        private void ArmAnglePick()
        {
            m_AnglePickArmed = !m_AnglePickArmed && SelectionHasRotatableObjects();
            if (m_AnglePickArmed)
            {
                m_HeightPickArmed = false;
                m_AlignPickArmed = false;
            }
        }

        public void TriggerMatchAngle()
        {
            if (ToolIsActive && m_Mode == Mode.Select)
            {
                ArmAnglePick();
            }
        }

        // Svaki označeni objekat na ugao uzora, u mestu.
        private void MatchSelectionAngle(Entity sourceEntity)
        {
            if (!EntityManager.TryGetComponent(sourceEntity, out Game.Objects.Transform sourceTransform))
            {
                return;
            }

            MatchSelectionAngleTo(YawOf(sourceTransform.m_Rotation), false, sourceEntity, $"e{sourceEntity.Index}");
        }

        // Uzor može da bude i put, raskrsnica ili ograda: pravac krive na
        // mestu klika (na čvoru pravac prve deonice koja ulazi u njega).
        private bool TryPickAngleSource(float3 position, out float yaw)
        {
            if (TryPickNetAt(position, out Entity sourceNode, out Entity sourceEdge, respectChips: false))
            {
                if (sourceNode != Entity.Null)
                {
                    GetNodeRealEdges(sourceNode, out Entity arm, out Entity _);
                    if (arm != Entity.Null &&
                        EntityManager.TryGetComponent(arm, out Game.Net.Edge armEdge) &&
                        EntityManager.TryGetComponent(arm, out Game.Net.Curve armCurve))
                    {
                        float2 armDirection = math.normalizesafe(MathUtils.Tangent(armCurve.m_Bezier, armEdge.m_Start == sourceNode ? 0f : 1f).xz, new float2(0f, 1f));
                        yaw = math.atan2(armDirection.x, armDirection.y);
                        return true;
                    }
                }

                if (sourceEdge != Entity.Null &&
                    EntityManager.TryGetComponent(sourceEdge, out Game.Net.Curve edgeCurve))
                {
                    MathUtils.Distance(edgeCurve.m_Bezier, position, out float t);
                    float2 edgeDirection = math.normalizesafe(MathUtils.Tangent(edgeCurve.m_Bezier, t).xz, new float2(0f, 1f));
                    yaw = math.atan2(edgeDirection.x, edgeDirection.y);
                    return true;
                }
            }

            if (TryPickLaneAt(position, out Entity sourceLane) &&
                EntityManager.TryGetComponent(sourceLane, out Game.Net.Curve laneCurve))
            {
                MathUtils.Distance(laneCurve.m_Bezier, position, out float laneT);
                float2 laneDirection = math.normalizesafe(MathUtils.Tangent(laneCurve.m_Bezier, laneT).xz, new float2(0f, 1f));
                yaw = math.atan2(laneDirection.x, laneDirection.y);
                return true;
            }

            yaw = 0f;
            return false;
        }

        // Put nema prednju stranu: uz allowFlip svaki objekat ide na onaj od
        // dva pravca duž puta koji mu je bliži, pa klupa okrenuta ka putu
        // ostaje okrenuta ka putu.
        private void MatchSelectionAngleTo(float targetYaw, bool allowFlip, Entity sourceEntity, string sourceLabel)
        {
            // Prvo popis onoga što se stvarno okreće: bez promene nema ni
            // undo zapisa ni Updated na nedirnutim stvarima.
            List<Entity> targets = new List<Entity>();
            List<float> deltas = new List<float>();
            foreach (Entity entity in m_Selected)
            {
                if (entity == sourceEntity ||
                    !EntityManager.Exists(entity) ||
                    !EntityManager.TryGetComponent(entity, out Game.Objects.Transform candidate) ||
                    (IsBuilding(entity) && !IsMovableBuilding(entity)))
                {
                    continue;
                }

                float d = AngleDelta(targetYaw, YawOf(candidate.m_Rotation));
                if (allowFlip)
                {
                    float flipped = AngleDelta(targetYaw + math.PI, YawOf(candidate.m_Rotation));
                    if (math.abs(flipped) < math.abs(d))
                    {
                        d = flipped;
                    }
                }

                if (math.abs(d) >= 0.0005f)
                {
                    targets.Add(entity);
                    deltas.Add(d);
                }
            }

            if (targets.Count == 0)
            {
                return;
            }

            PushTransformUndo();

            for (int i = 0; i < targets.Count; i++)
            {
                Entity entity = targets[i];
                Game.Objects.Transform transform = EntityManager.GetComponentData<Game.Objects.Transform>(entity);
                float delta = deltas[i];

                if (IsBuilding(entity))
                {
                    if (IsMovableBuilding(entity))
                    {
                        if (!m_SubPropCaptured.Contains(entity))
                        {
                            CaptureSubPropLayout(entity);
                        }

                        TransformBuilding(entity, float3.zero, delta, transform.m_Position);
                        ScheduleSubPropRestore(entity);
                        ScheduleDelayedSettle(entity);
                    }

                    continue;
                }

                transform.m_Rotation = math.normalize(math.mul(quaternion.RotateY(delta), transform.m_Rotation));
                WriteTransform(entity, transform);
                EntityManager.AddComponent<Updated>(entity);
                EntityManager.AddComponent<BatchesUpdated>(entity);
            }

            SettleAfterRotation();
            Mod.Log.Info($"Copaste: matched angle of {targets.Count} object(s) to {sourceLabel} ({math.degrees(targetYaw):F1}°)");
        }

        private static float AngleDelta(float target, float current)
        {
            float d = target - current;
            return math.atan2(math.sin(d), math.cos(d));
        }

        // Je li ovog frejma pritisnut bilo koji taster za visinu (puni ili fini).
        private bool HeightKeyPressedThisFrame()
        {
            return m_RaiseAction.WasPressedThisFrame() || m_LowerAction.WasPressedThisFrame() ||
                m_RaiseFineAction.WasPressedThisFrame() || m_LowerFineAction.WasPressedThisFrame();
        }

        // Fini deo pomaka visine: tap 10 cm, držanje sporo.
        private float GetFineHeightDelta()
        {
            float delta = 0f;
            float speed = kFineHeightSpeed * UnityEngine.Time.deltaTime;
            if (m_RaiseFineAction.WasPressedThisFrame())
            {
                delta += kFineHeightStep;
            }
            else if (m_RaiseFineAction.IsPressed())
            {
                delta += speed;
            }

            if (m_LowerFineAction.WasPressedThisFrame())
            {
                delta -= kFineHeightStep;
            }
            else if (m_LowerFineAction.IsPressed())
            {
                delta -= speed;
            }

            return delta;
        }

        // Dugmad panela uz Shift: isti fini korak.
        public void TriggerHeightFine(int steps)
        {
            if (!ToolIsActive || m_Mode == Mode.Relocate)
            {
                return;
            }

            float delta = steps * kFineHeightStep;
            if (m_Mode == Mode.Paste)
            {
                m_PasteHeightBoost += delta;
                m_PasteDirty = true;
            }
            else if (SelectionHasHeightTargets())
            {
                PushTransformUndo();
                AdjustSelectionHeight(delta);
            }
        }
    }
}
