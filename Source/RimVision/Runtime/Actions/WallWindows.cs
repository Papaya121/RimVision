using RimWorld;
using Verse;

namespace RimVision
{
    public sealed class CompProperties_WallWindow : CompProperties
    {
        public CompProperties_WallWindow() => compClass = typeof(CompWallWindow);
    }

    public sealed class CompWallWindow : ThingComp
    {
        internal enum Span { None, EastWest, NorthSouth }

        Span _span;
        internal Span Opening => _span;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref _span, "rimVisionWindowSpan");
        }

        internal bool CanCreate(Faction faction) => AvailableSpan(faction) != Span.None;

        internal bool TryCreate(Faction faction)
        {
            var span = AvailableSpan(faction);
            if (span == Span.None) return false;
            _span = span;
            ModHooks.Mesh(parent.Map, parent.Position, (ulong)MapMeshFlagDefOf.Buildings);
            return true;
        }

        Span AvailableSpan(Faction faction)
        {
            if (_span != Span.None || !parent.Spawned || faction == null || parent.Faction != faction ||
                parent.def.Fillage != FillCategory.Full || !(parent.Graphic is Graphic_Linked) ||
                parent.def.size.x != 1 || parent.def.size.z != 1) return Span.None;

            var map = parent.Map;
            var cell = parent.Position;
            bool eastWest = HasWall(map, cell + IntVec3.East) && HasWall(map, cell + IntVec3.West);
            bool northSouth = HasWall(map, cell + IntVec3.North) && HasWall(map, cell + IntVec3.South);
            if (eastWest == northSouth) return Span.None;
            return eastWest ? Span.EastWest : Span.NorthSouth;
        }

        static bool HasWall(Map map, IntVec3 cell) =>
            cell.InBounds(map) && cell.GetEdifice(map)?.def.building?.isWall == true;
    }

    public sealed partial class MapView
    {
        sealed partial class WorkActions
        {
            internal void MakeWallWindow(Thing target)
            {
                if (_view.SyncAction(RimVisionAction.MakeWallWindow, target)) return;
                if (_view.CanTouchCarryTarget(target) &&
                    target.TryGetComp<CompWallWindow>()?.TryCreate(_view.ControlledPawn.Faction) == true) return;
                _view.SayAction("Rim3D_ActionUnavailable".Translate().ToString());
            }
        }
    }
}
