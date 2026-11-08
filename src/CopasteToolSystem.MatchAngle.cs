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

            float targetYaw = YawOf(sourceTransform.m_Rotation);

            // Prvo popis onoga što se stvarno okreće: bez promene nema ni
            // undo zapisa ni Updated na nedirnutim stvarima.
            List<Entity> targets = new List<Entity>();
            foreach (Entity entity in m_Selected)
            {
                if (entity == sourceEntity ||
                    !EntityManager.Exists(entity) ||
                    !EntityManager.TryGetComponent(entity, out Game.Objects.Transform candidate) ||
                    (IsBuilding(entity) && !IsMovableBuilding(entity)))
                {
                    continue;
                }

                float d = targetYaw - YawOf(candidate.m_Rotation);
                d = math.atan2(math.sin(d), math.cos(d));
                if (math.abs(d) >= 0.0005f)
                {
                    targets.Add(entity);
                }
            }

            if (targets.Count == 0)
            {
                return;
            }

            PushTransformUndo();

            foreach (Entity entity in targets)
            {
                Game.Objects.Transform transform = EntityManager.GetComponentData<Game.Objects.Transform>(entity);
                float delta = targetYaw - YawOf(transform.m_Rotation);
                delta = math.atan2(math.sin(delta), math.cos(delta));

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
                        m_DelayedSettle[entity] = 4;
                    }

                    continue;
                }

                transform.m_Rotation = math.normalize(math.mul(quaternion.RotateY(delta), transform.m_Rotation));
                WriteTransform(entity, transform);
                EntityManager.AddComponent<Updated>(entity);
                EntityManager.AddComponent<BatchesUpdated>(entity);
            }

            SettleAfterRotation();
            Mod.Log.Info($"Copaste: matched angle of {targets.Count} object(s) to e{sourceEntity.Index} ({math.degrees(targetYaw):F1}°)");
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
