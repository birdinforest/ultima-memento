using System;
using Server.Localization;
using Server.Utilities;

namespace Server.Items
{
	/// <summary>
	/// Ensures a <see cref="HolySymbol"/> bound to a priest is in the player's possession,
	/// relocating a world-orphaned copy or creating a new empty symbol when none exists.
	/// </summary>
	public static class HolyManSymbolUtility
	{
		public enum EnsureResult
		{
			AlreadyOnPlayer,
			RelocatedFromWorld,
			CreatedNew
		}

		public static HolySymbol FindOnPlayer(Mobile from)
		{
			if (from == null)
				return null;

			HolySymbol sym = from.FindItemOnLayer(Layer.Trinket) as HolySymbol;
			if (sym != null && sym.owner == from && !sym.Deleted)
				return sym;

			sym = FindInContainer(from.Backpack, from);
			if (sym != null)
				return sym;

			return FindInContainer(from.BankBox, from);
		}

		private static HolySymbol FindInContainer(Container container, Mobile from)
		{
			if (container == null)
				return null;

			foreach (HolySymbol symbol in container.FindItemsByType<HolySymbol>(true))
			{
				if (symbol != null && !symbol.Deleted && symbol.owner == from)
					return symbol;
			}

			return null;
		}

		/// <summary>
		/// Returns true when a new symbol was created or one was moved into the player's backpack.
		/// </summary>
		public static bool EnsureForPlayer(Mobile from, bool notify)
		{
			return EnsureForPlayerDetailed(from, notify) != EnsureResult.AlreadyOnPlayer;
		}

		public static EnsureResult EnsureForPlayerDetailed(Mobile from, bool notify)
		{
			if (from == null)
				return EnsureResult.AlreadyOnPlayer;

			if (FindOnPlayer(from) != null)
				return EnsureResult.AlreadyOnPlayer;

			foreach (HolySymbol orphan in WorldUtilities.ForEachItem<HolySymbol>(s => s.owner == from && !s.Deleted))
			{
				from.AddToBackpack(orphan);
				if (notify)
				{
					from.SendMessage(
						StringCatalog.ResolveByKey(from.Account, "prop.holyman.symbol.recovered"));
				}

				return EnsureResult.RelocatedFromWorld;
			}

			from.AddToBackpack(new HolySymbol(from));
			if (notify)
			{
				from.SendMessage(
					StringCatalog.Resolve(from.Account, "You pull the symbol from the book and it binds to you."));
			}

			return EnsureResult.CreatedNew;
		}
	}
}