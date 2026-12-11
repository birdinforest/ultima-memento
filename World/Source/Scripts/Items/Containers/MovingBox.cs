using System;
using Server;
using Server.Localization;
using Server.Regions;
using Server.Mobiles;
using Server.Network;

namespace Server.Items
{
	[Furniture]
	[Flipable( 0xE3D, 0xE3C )]
    public class MovingBox : LargeCrate
    {
		public override CraftResource DefaultResource{ get{ return CraftResource.RegularWood; } }

		private int m_MaxWeightDefault = 10000;
		public override int DefaultMaxWeight{ get{ return m_MaxWeightDefault; } }

		public static bool IsEnabled()
		{
			return true;
		}

		[Constructable]
		public MovingBox() : base()
		{
			Weight = 1.0;
			MaxItems = 10000;
			Name = "housing crate";
			Hue = 0xAC0;
		}

		public override void OnDoubleClick( Mobile from )
		{
			Region reg = Region.Find( from.Location, from.Map );

			if ( !IsEnabled() )
			{
                from.SendMessage(StringCatalog.Resolve(from.Account, "The crate doesn't seem to open as the wood is warped."));
			}
			else if ( !Movable || IsSecure || IsLockedDown )
			{
                from.SendMessage(StringCatalog.Resolve(from.Account, "The crate cannot be locked down if you want to open it."));
			}
			else if ( from == owner && ( from.Region is HouseRegion || reg.IsPartOf( "the Bank" ) ) )
			{
				Open( from );
			}
			else
            {
                from.SendMessage(StringCatalog.Resolve(from.Account, "Only the crate owner can open this, and while in a home or bank."));
            }
		}

		public override bool OnDragDropInto( Mobile from, Item dropped, Point3D p )
        {
			Region reg = Region.Find( from.Location, from.Map );

			if ( !IsEnabled() )
			{
                from.SendMessage(StringCatalog.Resolve(from.Account, "The crate doesn't seem to open as the wood is warped."));
                return false;
			}
			else if ( !Movable || IsSecure || IsLockedDown )
			{
                from.SendMessage(StringCatalog.Resolve(from.Account, "The crate cannot be locked down if you want to open it."));
			}
			else if ( from == owner && ( from.Region is HouseRegion || reg.IsPartOf( "the Bank" ) ) )
			{
				return base.OnDragDropInto(from, dropped, p);
			}
			else
            {
                from.SendMessage(StringCatalog.Resolve(from.Account, "Only the crate owner can open this, and while in a home or bank."));
                return false;
            }

            return base.OnDragDropInto(from, dropped, p);
        }

		public override bool OnDragDrop( Mobile from, Item dropped )
        {
			Region reg = Region.Find( from.Location, from.Map );

			if ( !IsEnabled() )
			{
                from.SendMessage(StringCatalog.Resolve(from.Account, "The crate doesn't seem to open as the wood is warped."));
                return false;
			}
			else if ( !Movable || IsSecure || IsLockedDown )
			{
                from.SendMessage(StringCatalog.Resolve(from.Account, "The crate cannot be locked down if you want to open it."));
			}
			else if ( from == owner && ( from.Region is HouseRegion || reg.IsPartOf( "the Bank" ) ) )
			{
				return base.OnDragDrop(from, dropped);
			}
			else
            {
                from.SendMessage(StringCatalog.Resolve(from.Account, "Only the crate owner can open this, and while in a home or bank."));
                return false;
            }

            return base.OnDragDrop(from, dropped);
        }

        public override void AddNameProperties(ObjectPropertyList list)
		{
            base.AddNameProperties(list);
			if ( owner != null )
			{
				if (BuildingPropertyListLocale != null)
					AddLocalizedProperty(list, "prop.container.movingbox.belongs", owner.Name);
				else
					list.Add( 1070722, "Belongs to " + owner.Name + "" );
			}
        }

		public override bool OnDragLift( Mobile from )
		{
			if ( owner == null ){ owner = from; }
			return true;
		}

		public MovingBox( Serial serial ) : base( serial )
		{
		}

		public override void Serialize( GenericWriter writer )
		{
			base.Serialize( writer );
			writer.Write( (int) 0 ); // version
			writer.Write( (Mobile)owner);
		}

		public override void Deserialize( GenericReader reader )
		{
			base.Deserialize( reader );
			int version = reader.ReadInt();
			owner = reader.ReadMobile();
			Weight = 1.0;
			MaxItems = 10000;
			Name = "housing crate";
			Hue = 0xAC0;
		}

		// Keep the crate's own totals accurate. Only its contribution to carried storage is waived.
		protected override bool CountsContentsInParent( TotalType type, IEntity parent, Item movedItem, IEntity destination )
		{
			if ( type == TotalType.Gold || !Movable || IsSecure )
				return true;

			while ( parent is Item container )
			{
				// A bank or another housing crate must account for its own complete contents.
				if ( container is BankBox || container is MovingBox || container.IsSecure || container.IsLockedDown )
					return true;

				parent = container == movedItem ? destination : container.ParentEntity;
			}

			return !(parent is PlayerMobile);
		}

		private bool CanAccessContents( Mobile from )
		{
			return from.AccessLevel >= AccessLevel.GameMaster || (from == owner && Movable && !IsSecure && !IsLockedDown);
		}

		public override bool IsChildVisibleTo( Mobile from, Item child )
		{
			return CanAccessContents( from ) && base.IsChildVisibleTo( from, child );
		}

		public override bool CheckLift( Mobile from, Item item, ref LRReason reject )
		{
			if ( item != this && !CanAccessContents( from ) )
			{
				reject = LRReason.CannotLift;
				return false;
			}
			return base.CheckLift( from, item, ref reject );
		}

		public override bool CheckItemUse( Mobile from, Item item )
		{
			return (item == this || CanAccessContents( from )) && base.CheckItemUse( from, item );
		}

		public override bool CheckHold( Mobile from, Item item, bool message, bool checkItems, int plusItems, int plusWeight )
		{
			return CanAccessContents( from ) && base.CheckHold( from, item, message, checkItems, plusItems, plusWeight );
		}

		public Mobile owner;
		[CommandProperty( AccessLevel.GameMaster )]
		public Mobile Owner { get{ return owner; } set{ owner = value; } }
	}
}