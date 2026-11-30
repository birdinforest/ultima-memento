using System;
using System.Linq;
using Server.Items;
using Server.Mobiles;

namespace Server.Misc
{
    // Interior door positions are copied from the FE FinalLaboratory layout.
    public static class FrostAndEmberWorksLayout
    {
        private sealed class DoorSpec
        {
            public readonly string Role;
            public readonly Point3D Post;
            public readonly DoorFacing Facing;
            public readonly bool Iron;
            public DoorSpec(string role, int x, int y, int z, int facing, bool iron)
            { Role = role; Post = new Point3D(x, y, z); Facing = (DoorFacing)facing; Iron = iron; }
        }
        private static readonly DoorSpec[] Doors =
        {
            new DoorSpec("west-containment-0", 6733, 2987, 0, 7, false),
            new DoorSpec("west-containment-1", 6733, 2988, 0, 6, false),
            new DoorSpec("west-intake-0", 6733, 3012, 0, 7, false),
            new DoorSpec("west-intake-1", 6733, 3013, 0, 6, false),
            new DoorSpec("west-service-0", 6733, 3017, 0, 7, false),
            new DoorSpec("west-service-1", 6733, 3018, 0, 6, false),
            new DoorSpec("east-containment-0", 6744, 2983, 0, 7, false),
            new DoorSpec("east-containment-1", 6744, 2984, 0, 6, false),
            new DoorSpec("east-power-0", 6744, 3003, 0, 7, false),
            new DoorSpec("east-power-1", 6744, 3004, 0, 6, false),
            new DoorSpec("east-service-0", 6744, 3017, 0, 7, false),
            new DoorSpec("east-service-1", 6744, 3018, 0, 6, false),
            new DoorSpec("ascension-0", 6738, 2976, 0, 0, false),
            new DoorSpec("ascension-1", 6739, 2976, 0, 1, false),
            new DoorSpec("west-transfer-0", 6724, 3000, 0, 0, false),
            new DoorSpec("west-transfer-1", 6725, 3000, 0, 1, false),
            new DoorSpec("east-transfer-0", 6763, 3000, 0, 0, false),
            new DoorSpec("east-transfer-1", 6764, 3000, 0, 1, false),
            new DoorSpec("intake-theatre-0", 6718, 3014, 0, 7, false),
            new DoorSpec("intake-theatre-1", 6718, 3015, 0, 6, false),
            new DoorSpec("power-blood-0", 6758, 3013, 0, 7, false),
            new DoorSpec("power-blood-1", 6758, 3014, 0, 6, false),
            new DoorSpec("daemon-cell-2978-0", 6716, 2981, 0, 7, true),
            new DoorSpec("daemon-cell-2978-1", 6716, 2982, 0, 6, true),
            new DoorSpec("daemon-cell-2989-0", 6716, 2993, 0, 7, true),
            new DoorSpec("daemon-cell-2989-1", 6716, 2994, 0, 6, true),
            new DoorSpec("greater-cell-0", 6758, 2987, 0, 7, true),
            new DoorSpec("greater-cell-1", 6758, 2988, 0, 6, true),
            new DoorSpec("holding-3014-0", 6713, 3014, 0, 0, true),
            new DoorSpec("holding-3014-1", 6714, 3014, 0, 1, true),
            new DoorSpec("records-store-0", 6746, 3028, 0, 7, false),
            new DoorSpec("records-store-1", 6746, 3029, 0, 6, false),
        };
        private sealed class SpawnSpec
        {
            public readonly string Role, Type;
            public readonly Point3D Post;
            public readonly int Count, Range;
            public SpawnSpec(string role, string type, int x, int y, int count, int range)
            { Role = role; Type = type; Post = new Point3D(x, y, 0); Count = count; Range = range; }
        }
        private static readonly SpawnSpec[] Spawns =
        {
            new SpawnSpec("receiving-warriors", "FrostAndEmberWorksWarrior", 6733, 3023, 2, 2),
            new SpawnSpec("receiving-wizard", "FrostAndEmberWorksWizard", 6742, 3021, 1, 1),
            new SpawnSpec("intake-guards", "FrostAndEmberWorksWarrior", 6724, 3016, 2, 2),
            new SpawnSpec("intake-wizard", "FrostAndEmberWorksWizard", 6725, 3009, 1, 1),
            new SpawnSpec("escaped-subjects", "FrostAndEmberWorksDaemon", 6728, 3018, 2, 2),
            new SpawnSpec("daemon-cell-a", "FrostAndEmberWorksDaemon", 6710, 2982, 2, 1),
            new SpawnSpec("daemon-cell-b", "FrostAndEmberWorksDaemon", 6710, 2994, 2, 1),
            new SpawnSpec("daemon-observers", "FrostAndEmberWorksWizard", 6727, 2987, 2, 2),
            new SpawnSpec("daemon-security", "FrostAndEmberWorksWarrior", 6724, 2995, 2, 2),
            new SpawnSpec("blood-forms", "FrostAndEmberWorksBloodSubject", 6750, 3010, 3, 2),
            new SpawnSpec("blood-technician", "FrostAndEmberWorksWizard", 6750, 3020, 1, 1),
            new SpawnSpec("power-guards", "FrostAndEmberWorksWarrior", 6765, 3010, 2, 2),
            new SpawnSpec("power-wizard", "FrostAndEmberWorksWizard", 6767, 3020, 1, 1),
            new SpawnSpec("balron-subjects", "FrostAndEmberWorksBalron", 6767, 2987, 2, 2),
            new SpawnSpec("greater-observers", "FrostAndEmberWorksWizard", 6752, 2986, 2, 1),
            new SpawnSpec("greater-security", "FrostAndEmberWorksWarrior", 6751, 2996, 2, 2),
            new SpawnSpec("spine-patrol", "FrostAndEmberWorksWarrior", 6738, 3006, 2, 2),
            new SpawnSpec("spine-arcanists", "FrostAndEmberWorksWizard", 6739, 2987, 2, 1),
            new SpawnSpec("chamber-warriors", "FrostAndEmberWorksWarrior", 6732, 2969, 2, 2),
            new SpawnSpec("chamber-wizards", "FrostAndEmberWorksWizard", 6747, 2969, 2, 2),
            new SpawnSpec("chamber-balron", "FrostAndEmberWorksBalron", 6739, 2962, 1, 1),
        };
        public static void PlaceDoors()
        {
            if (!FrostAndEmber.Enabled) return;
            foreach (DoorSpec spec in Doors)
            {
                var existing = World.Items.Values.OfType<FrostAndEmberWorksInteriorDoor>()
                    .FirstOrDefault(door => !door.Deleted && door.Role == spec.Role);
                if (existing != null) continue; // A staff-moved door stays where it was moved.
                new FrostAndEmberWorksInteriorDoor(spec.Role, spec.Facing, spec.Iron)
                    .MoveToWorld(spec.Post, Map.Sosaria);
            }
            foreach (var door in World.Items.Values.OfType<FrostAndEmberWorksInteriorDoor>().Where(d => !d.Deleted))
            {
                string pair = door.Role.Substring(0, door.Role.Length - 1);
                door.Link = World.Items.Values.OfType<FrostAndEmberWorksInteriorDoor>()
                    .FirstOrDefault(other => !other.Deleted && other != door && other.Role.StartsWith(pair));
            }
        }
        public static void PlaceSpawners()
        {
            if (!FrostAndEmber.Enabled) return;
            foreach (SpawnSpec spec in Spawns)
            {
                if (World.Items.Values.OfType<FrostAndEmberWorksSpawner>()
                    .Any(existing => !existing.Deleted && existing.Role == spec.Role)) continue;
                var spawner = new FrostAndEmberWorksSpawner(spec.Role, spec.Type, spec.Count, spec.Range);
                spawner.MoveToWorld(spec.Post, Map.Sosaria);
                spawner.Respawn();
            }
        }
    }
}

namespace Server.Items
{
    public class FrostAndEmberWorksSpawner : PremiumSpawner
    {
        public string Role { get; private set; }
        public FrostAndEmberWorksSpawner(string role, string type, int count, int range) : base(type)
        {
            Role = role; Count = count; HomeRange = range; WalkingRange = range; Team = 6740;
            MinDelay = TimeSpan.FromMinutes(8); MaxDelay = TimeSpan.FromMinutes(12);
        }
        public FrostAndEmberWorksSpawner(Serial serial) : base(serial) { }
        public override void Serialize(GenericWriter writer)
        { base.Serialize(writer); writer.Write(0); writer.Write(Role); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Role = reader.ReadString(); Team = 6740; }
    }
    public class FrostAndEmberWorksInteriorDoor : BaseDoor
    {
        public string Role { get; private set; }
        public FrostAndEmberWorksInteriorDoor(string role, DoorFacing facing, bool iron)
            : base((iron ? 0x824 : 0x6C5) + 2 * (int)facing,
                (iron ? 0x825 : 0x6C6) + 2 * (int)facing,
                0xEC, 0xF3, GetOffset(facing))
        { Role = role; Movable = false; }
        public FrostAndEmberWorksInteriorDoor(Serial serial) : base(serial) { }
        public override void Serialize(GenericWriter writer)
        { base.Serialize(writer); writer.Write(0); writer.Write(Role); }
        public override void Deserialize(GenericReader reader)
        { base.Deserialize(reader); reader.ReadInt(); Role = reader.ReadString(); Movable = false; }
    }
}
