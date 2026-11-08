// Copaste — saradnja sa Anarchy modom bez reference na njegov DLL.
//
// Dva njegova tipa se traže po imenu kroz refleksiju pri startu alata:
// PreventOverride (nalepljeni prop ostaje vidljiv i kad se preklapa) i
// TransformRecord (Anarchy ga daje objektu sa zaključanom visinom i svaki
// put kad objekat dobije Updated vraća mu Transform iz zapisa). Bez usklađi-
// vanja zapisa bi se svako naše pomeranje, rotacija ili podizanje takvog
// objekta tiho poništilo već u istom frejmu. Zato svaki upis Transform-a
// ide kroz WriteTransform, koji zapis prepiše na novu vrednost, lokalno u
// odnosu na vlasnika kad ga objekat ima, isto kako Anarchy sam računa.

namespace Copaste
{
    using Colossal.Entities;
    using Game.Common;
    using Game.Objects;
    using Unity.Entities;
    using Unity.Mathematics;

    public partial class CopasteToolSystem
    {
        private bool m_HasTransformRecord;
        private ComponentType m_TransformRecordType;
        private System.Type m_TransformRecordClrType;
        private System.Reflection.FieldInfo m_TransformRecordPosition;
        private System.Reflection.FieldInfo m_TransformRecordRotation;
        private System.Reflection.MethodInfo m_SetTransformRecord;

        private void BindAnarchyTransformRecord(System.Type type)
        {
            System.Reflection.FieldInfo position = type.GetField("m_Position");
            System.Reflection.FieldInfo rotation = type.GetField("m_Rotation");
            if (position == null || rotation == null ||
                position.FieldType != typeof(float3) || rotation.FieldType != typeof(quaternion))
            {
                Mod.Log.Info($"Anarchy TransformRecord has an unexpected layout ({type.FullName}); records are left alone");
                return;
            }

            System.Reflection.MethodInfo generic = null;
            foreach (System.Reflection.MethodInfo method in typeof(EntityManager).GetMethods())
            {
                if (method.Name != "SetComponentData" || !method.IsGenericMethodDefinition)
                {
                    continue;
                }

                System.Reflection.ParameterInfo[] parameters = method.GetParameters();
                if (parameters.Length == 2 && parameters[0].ParameterType == typeof(Entity))
                {
                    generic = method;
                    break;
                }
            }

            if (generic == null)
            {
                return;
            }

            m_SetTransformRecord = generic.MakeGenericMethod(type);
            m_TransformRecordPosition = position;
            m_TransformRecordRotation = rotation;
            m_TransformRecordClrType = type;
            m_TransformRecordType = new ComponentType(type);
            m_HasTransformRecord = true;
            Mod.Log.Info($"Anarchy TransformRecord found: {type.FullName}");
        }

        // Jedini put kojim alat upisuje Game.Objects.Transform.
        private void WriteTransform(Entity entity, Game.Objects.Transform transform)
        {
            EntityManager.SetComponentData(entity, transform);
            SyncAnarchyTransformRecord(entity, transform);
        }

        private void SyncAnarchyTransformRecord(Entity entity, Game.Objects.Transform world)
        {
            if (!m_HasTransformRecord || !EntityManager.HasComponent(entity, m_TransformRecordType))
            {
                return;
            }

            // Zapis pod-objekta je lokalan u odnosu na vlasnika (zgradu ili
            // čvor), kao što ga Anarchy sam računa.
            Game.Objects.Transform record = world;
            if (EntityManager.TryGetComponent(entity, out Owner owner))
            {
                if (EntityManager.TryGetComponent(owner.m_Owner, out Game.Objects.Transform ownerTransform))
                {
                    record = ObjectUtils.WorldToLocal(ObjectUtils.InverseTransform(ownerTransform), world);
                }
                else if (EntityManager.TryGetComponent(owner.m_Owner, out Game.Net.Node ownerNode))
                {
                    Game.Objects.Transform nodeTransform = new Game.Objects.Transform(ownerNode.m_Position, ownerNode.m_Rotation);
                    record = ObjectUtils.WorldToLocal(ObjectUtils.InverseTransform(nodeTransform), world);
                }
            }

            try
            {
                object boxed = System.Activator.CreateInstance(m_TransformRecordClrType);
                m_TransformRecordPosition.SetValue(boxed, record.m_Position);
                m_TransformRecordRotation.SetValue(boxed, record.m_Rotation);
                m_SetTransformRecord.Invoke(EntityManager, new object[] { entity, boxed });
            }
            catch (System.Exception e)
            {
                // Jednom i dosta: dalje se zapis ne dira, alat radi kao bez Anarchy-ja.
                m_HasTransformRecord = false;
                Mod.Log.Warn($"Anarchy TransformRecord update failed, records are left alone from now on: {e.Message}");
            }
        }
    }
}
