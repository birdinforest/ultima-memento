using System;
using System.Linq;

namespace Server.Items
{
    // A saved marker keeps world layouts from being rebuilt after staff edits them.
    public class WorldLayoutSetupState : Item
    {
        private static bool restoringAfterWorldBuild;
        public string Key { get; private set; }

        private WorldLayoutSetupState(string key) : base(1)
        {
            Key = key;
            Visible = false;
            Movable = false;
            Name = "world layout initialization state";
        }

        public WorldLayoutSetupState(Serial serial) : base(serial) { }

        public static void EnsureOnce(string key, Func<bool> hasSavedLayout, Action initialSetup)
        {
            if (World.Items.Values.OfType<WorldLayoutSetupState>().Any(i => !i.Deleted && i.Key == key))
            {
                if (restoringAfterWorldBuild && !hasSavedLayout())
                    initialSetup();
                return;
            }
            if (!hasSavedLayout())
                initialSetup();
            new WorldLayoutSetupState(key).MoveToWorld(Point3D.Zero, Map.Internal);
        }

        public static void RestoreAfterWorldBuild(Action restore)
        {
            restoringAfterWorldBuild = true;
            try { restore(); }
            finally { restoringAfterWorldBuild = false; }
        }

        public override void Serialize(GenericWriter writer)
        {
            base.Serialize(writer);
            writer.Write(0);
            writer.Write(Key);
        }

        public override void Deserialize(GenericReader reader)
        {
            base.Deserialize(reader);
            reader.ReadInt();
            Key = reader.ReadString();
        }
    }
}
