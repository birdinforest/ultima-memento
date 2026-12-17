using System;
using System.Collections.Generic;
using Server;
using Server.Gumps;
using Server.Network;
using Server.Localization;

namespace Server.Items
{
	public class CurseItem : LockableContainer
	{
		public override bool DisplayLootType{ get{ return false; } }
		public override bool DisplaysContent{ get{ return false; } }
		public override bool DisplayWeight{ get{ return false; } }
		public override string DisplayNameLocalizationKey => "item.trap.curse.item";

		private Timer m_AutoRemoveTimer;

		[Constructable]
		public CurseItem() : base( 0x9A8 )
		{
			Name = "cursed item";
			Locked = true;
			LockLevel = 1000;
			MaxLockLevel = 1000;
			RequiredSkill = 1000;
			Weight = 40.0;
			VirtualContainer = true;
			ColorText1 = StringCatalog.ResolveByKey(null, "trap.curse.colortext1");
			ColorText3 = StringCatalog.ResolveByKey(null, "trap.curse.colortext3");
			ColorText4 = StringCatalog.ResolveByKey(null, "trap.curse.colortext4");
			ColorText5 = StringCatalog.ResolveByKey(null, "trap.curse.colortext5");
			ColorHue1 = ColorHue3 = ColorHue4 = ColorHue5 = "E15656";

			m_AutoRemoveTimer = Timer.DelayCall(TimeSpan.FromHours(24), new TimerCallback(RemoveCurse));
		}

		public override void OnDoubleClick( Mobile from )
		{
			if ( from.Skills.Spiritualism.Value >= 70 )
			{
				if ( from.CheckSkill( SkillName.Spiritualism, 70, 120 ) )
				{
					if ( TryRelease( from ) )
						from.SendMessage( StringCatalog.ResolveByKey(from.Account, "trap.curse.success") );
				}
				else
				{
					from.SendMessage( StringCatalog.ResolveByKey(from.Account, "trap.curse.failure") );
				}
			}
			else
			{
				from.SendMessage( StringCatalog.ResolveByKey(from.Account, "trap.curse.noskills") );
			}
		}

		public void RemoveCurse()
		{
			if ( !TryRelease( null ) && !Deleted && Items.Count > 0 )
			{
				m_AutoRemoveTimer?.Stop();
				m_AutoRemoveTimer = Timer.DelayCall( TimeSpan.FromMinutes( 5 ), RemoveCurse );
			}
		}

		private bool TryRelease( Mobile from )
		{
			// GetTotal hides the contents of this virtual container, even when occupied.
			if ( Deleted || HeldBy != null || Items.Count == 0 )
				return false;

			Mobile owner = RootParent as Mobile;
			foreach ( Item item in new List<Item>( Items ) )
			{
				if ( owner != null )
				{
					// AddToBackpack drops rejected items at the owner's feet.
					Container pack = owner.Backpack;
					if ( pack == null || !pack.TryDropItem( owner, item, from == owner ) )
						return false;
				}
				else if ( Parent is Container parent )
				{
					// Replace the wrapper in storage, never use container-relative world coordinates.
					parent.DropItem( item );
				}
				else if ( Parent == null && Map != null && Map != Map.Internal )
					item.MoveToWorld( Location, Map );
				else
					return false;
			}

			if ( Items.Count != 0 )
				return false;

			Delete();
			return true;
		}

		public override void OnDelete()
		{
			m_AutoRemoveTimer?.Stop();
			m_AutoRemoveTimer = null;
			base.OnDelete();
		}

		public override bool TryDropItem( Mobile from, Item dropped, bool sendFullMessage )
		{
			return false;
		}

		public override bool CheckLocked( Mobile from )
		{
			return true;
		}

		public override bool OnDragDropInto( Mobile from, Item item, Point3D p )
		{
			return false;
		}

		public override int GetTotal(TotalType type)
        {
			return 0;
        }

		public CurseItem( Serial serial ) : base( serial )
		{
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int) 0 ); // version
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			if ( Items.Count > 0 )
			{
				m_AutoRemoveTimer = Timer.DelayCall(TimeSpan.FromHours(24), new TimerCallback(RemoveCurse));
			}
		}

		public override void AddNameProperties(ObjectPropertyList list)
		{
			base.AddNameProperties(list);
			if ( BuildingPropertyListLocale != null )
				AddLocalizedProperty( list, "trap.curse.tooltip" );
			else
				list.Add(1049644, StringCatalog.ResolveByKey(null, "trap.curse.tooltip"));
		}
	}
}
