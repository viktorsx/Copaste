// Copaste — dovršavanje izgradnje nalepljenih zgrada dok je igra na pauzi.
//
// Paste zgradi doda UnderConstruction sa progresom preko 100 i igrin
// BuildingConstructionSystem je završi: pločnici, prilazi, pod-propovi,
// spoj sa putem, pa skine UnderConstruction. Taj sistem radi samo u
// GameSimulation fazi, a nje nema dok je igra na pauzi, pa nalepljena kuća
// stoji nedovršena, bez puta i nepomična, dok se ne pusti vreme.
//
// Sam sistem je samostalan i piše kroz EndFrameBarrier, ali taj barijer
// dozvoljava nove command buffere tek posle AllowBarrier-a u MainLoop-u, a
// ToolUpdate (naš alat) ide PRE toga: poziv odatle baca "Trying to create
// EntityCommandBuffer when it's not allowed". PostSimulation faza ide svakog
// frejma, i na pauzi, iz SimulationSystem-a u LateUpdate-u, dakle u
// dozvoljenom prozoru. Zato alat samo zatraži, a ovaj sistem pozove.
// Samo na pauzi: u toku simulacije bi dupli poziv u istom frejmu napravio
// pločnike dvaput, a igra to ionako završi sama u sledećem koraku.

namespace Copaste
{
    using Game;
    using Game.Simulation;
    using Unity.Entities;

    public partial class CopasteConstructionSystem : GameSystemBase
    {
        private SimulationSystem m_SimulationSystem;
        private BuildingConstructionSystem m_ConstructionSystem;
        private int m_Pending;

        public void Request(int pendingBuildings)
        {
            m_Pending = pendingBuildings;
        }

        protected override void OnCreate()
        {
            base.OnCreate();
            m_SimulationSystem = World.GetOrCreateSystemManaged<SimulationSystem>();
            m_ConstructionSystem = World.GetOrCreateSystemManaged<BuildingConstructionSystem>();
        }

        protected override void OnUpdate()
        {
            if (m_Pending <= 0)
            {
                return;
            }

            int pending = m_Pending;
            m_Pending = 0;
            if (m_SimulationSystem == null || m_ConstructionSystem == null || m_SimulationSystem.selectedSpeed > 0f)
            {
                return;
            }

            // Igrin sistem obradi SVE zgrade u izgradnji u gradu, ne samo
            // nalepljene: svaka od njih dobije jedan korak napretka (1/64
            // igrinog intervala) po zahtevu. Prihvaceno kao mala, ogranicena
            // posledica; zahtev ide najvise jednom po stampu.
            m_ConstructionSystem.Update();
            Mod.Log.Info($"Copaste: construction finished while paused for {pending} pasted building(s)");
        }
    }
}
