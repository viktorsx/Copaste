// Copaste — doterivanje ghost pregleda PRE renderovanja u istom frejmu.
//
// Alat u ToolUpdate fazi tek emituje definicije; igra Temp entitete napravi
// kasnije u frejmu (Modification faze), pa ih renderuje. Kad alat izgled
// (seed, boja, Stack, zastavice Elevation) upisuje iz svog OnUpdate-a, stiže
// tek u SLEDEĆEM frejmu, a dok se miš pomera svaki frejm pravi nove Temp
// entitete: na ekranu je uvek svež, nedoteran ghost (prop u vazduhu sa
// podnožjem do zemlje). Ovaj sistem ide u Modification5, posle nastanka
// Temp entiteta a pre renderovanja, i pozove isto doterivanje.

namespace Copaste
{
    using Game;
    using Unity.Entities;

    public partial class CopastePreviewFixSystem : GameSystemBase
    {
        private CopasteToolSystem m_Tool;

        protected override void OnCreate()
        {
            base.OnCreate();
            m_Tool = World.GetOrCreateSystemManaged<CopasteToolSystem>();
        }

        protected override void OnUpdate()
        {
            m_Tool?.RefreshPreviewLook();
        }
    }
}
