using System;
using Server.Engines.QuestJournal;
using Server.Misc;

namespace Server.Mobiles
{
	[PropertyObject]
	public class PlayerQuestContext
	{
		public PlayerQuestContext()
		{
		}

		public PlayerQuestContext(GenericReader reader)
		{
			int version = reader.ReadInt();

			AssassinQuest = reader.ReadString();
			BardsTaleQuest = reader.ReadString();
			EpicQuestName = reader.ReadString();
			EpicQuestNumber = reader.ReadInt();
			FishingQuest = reader.ReadString();
			MessageQuest = reader.ReadString();
			StandardQuest = reader.ReadString();
			ThiefQuest = reader.ReadString();

			if (version >= 1)
			{
				FrostAndEmberStage = reader.ReadInt();
				FrostAndEmberSocietyRoute = reader.ReadBool();
			}
			if (version >= 2)
				FrostAndEmberSocietyNamedGlenn = reader.ReadBool();
		if (version >= 3)
		{
			FrostAndEmberShardAwarded = reader.ReadBool();
			FrostAndEmberOathsunderClaimed = reader.ReadBool();
		}
		if (version >= 4)
		{
			FrostAndEmberVindicator = reader.ReadBool();
			FrostAndEmberLedgerTitle = reader.ReadBool();
			FrostAndEmberSocietyPaymentClaimed = reader.ReadBool();
		}
			if (version >= 5)
				_frostAndEmberDiscoveries = (FrostAndEmberDiscovery)reader.ReadInt();
            if (version >= 6)
            {
                FrostAndEmberMedallionClaimed = reader.ReadBool();
                FrostwardExpiresUtc = reader.ReadDateTime();
                FrostwardReadyUtc = reader.ReadDateTime();
            }
            if (version >= 7)
            {
                Resonance = reader.ReadInt();
                Relic = reader.ReadItem();
                LastChoice = reader.ReadDateTime();
            }
            if (version >= 8) TrialUntil = reader.ReadDateTime();
            // Former sword users have never selected a separate relic. Reclaim unused trial clocks.
            if (Resonance == 1) Resonance = 0;
            if (Resonance == 0) TrialUntil = LastChoice = DateTime.MinValue;
		}

		[CommandProperty(AccessLevel.GameMaster)]
		public string AssassinQuest { get; set; }

		[CommandProperty(AccessLevel.GameMaster)]
		public string BardsTaleQuest { get; set; }

		[CommandProperty(AccessLevel.GameMaster)]
		public string EpicQuestName { get; set; }

		[CommandProperty(AccessLevel.GameMaster)]
		public int EpicQuestNumber { get; set; }

		[CommandProperty(AccessLevel.GameMaster)]
		public string FishingQuest { get; set; }

		[CommandProperty(AccessLevel.GameMaster)]
		public string MessageQuest { get; set; }

		[CommandProperty(AccessLevel.GameMaster)]
		public string StandardQuest { get; set; }

		[CommandProperty(AccessLevel.GameMaster)]
		public string ThiefQuest { get; set; }

		internal PlayerMobile FrostAndEmberOwner { get; set; }
		private int _frostAndEmberStage;
		private bool _frostAndEmberSocietyRoute, _frostAndEmberSocietyNamedGlenn, _frostAndEmberShardAwarded;
		private FrostAndEmberDiscovery _frostAndEmberDiscoveries;
		public int FrostAndEmberStage
		{
			get { return _frostAndEmberStage; }
			set
			{
				bool changed = value != _frostAndEmberStage;
				bool advanced = value > _frostAndEmberStage;
				_frostAndEmberStage = value;
				if (advanced && FrostAndEmberOwner != null)
					Server.Misc.FrostAndEmberAchievements.Sync(FrostAndEmberOwner);
				if (value == 0)
					_frostAndEmberDiscoveries = FrostAndEmberDiscovery.None;
				if (changed)
					NotifyFrostAndEmberJournal();
			}
		}
		public bool FrostAndEmberSocietyRoute
		{
			get { return _frostAndEmberSocietyRoute; }
			set { SetFrostAndEmberJournalFlag(ref _frostAndEmberSocietyRoute, value); }
		}

		public bool FrostAndEmberSocietyNamedGlenn
		{
			get { return _frostAndEmberSocietyNamedGlenn; }
			set { SetFrostAndEmberJournalFlag(ref _frostAndEmberSocietyNamedGlenn, value); }
		}

		public bool FrostAndEmberShardAwarded
		{
			get { return _frostAndEmberShardAwarded; }
			set { SetFrostAndEmberJournalFlag(ref _frostAndEmberShardAwarded, value); }
		}

		private void SetFrostAndEmberJournalFlag(ref bool field, bool value)
		{
			if (field == value)
				return;
			field = value;
			NotifyFrostAndEmberJournal();
		}

		internal bool HasFrostAndEmberDiscovery(FrostAndEmberDiscovery discovery)
		{
			return (_frostAndEmberDiscoveries & discovery) != 0;
		}

		internal void RecordFrostAndEmberDiscovery(FrostAndEmberDiscovery discovery)
		{
			if (HasFrostAndEmberDiscovery(discovery))
				return;
			_frostAndEmberDiscoveries |= discovery;
			NotifyFrostAndEmberJournal();
		}

		private void NotifyFrostAndEmberJournal()
		{
			if (FrostAndEmberOwner != null)
				QuestJournal.StoryChanged(FrostAndEmberOwner);
		}
		public bool FrostAndEmberOathsunderClaimed { get; set; }
		public bool FrostAndEmberVindicator { get; set; }
		public bool FrostAndEmberLedgerTitle { get; set; }
		public bool FrostAndEmberSocietyPaymentClaimed { get; set; }

        public bool FrostAndEmberMedallionClaimed { get; set; }
        public DateTime FrostwardExpiresUtc { get; set; }
        public DateTime FrostwardReadyUtc { get; set; }

		public int Resonance;
        public Item Relic;
        public DateTime LastChoice;
        public DateTime TrialUntil;
        public void Serialize(GenericWriter writer)
		{
			writer.Write(8);

			writer.Write(AssassinQuest);
			writer.Write(BardsTaleQuest);
			writer.Write(EpicQuestName);
			writer.Write(EpicQuestNumber);
			writer.Write(FishingQuest);
			writer.Write(MessageQuest);
			writer.Write(StandardQuest);
			writer.Write(ThiefQuest);
			writer.Write(FrostAndEmberStage);
			writer.Write(FrostAndEmberSocietyRoute);
			writer.Write(FrostAndEmberSocietyNamedGlenn);
			writer.Write(FrostAndEmberShardAwarded);
			writer.Write(FrostAndEmberOathsunderClaimed);
			writer.Write(FrostAndEmberVindicator);
			writer.Write(FrostAndEmberLedgerTitle);
			writer.Write(FrostAndEmberSocietyPaymentClaimed);
			writer.Write((int)_frostAndEmberDiscoveries);
            writer.Write(FrostAndEmberMedallionClaimed);
            writer.Write(FrostwardExpiresUtc);
            writer.Write(FrostwardReadyUtc);
            writer.Write(Resonance);
            writer.Write(Relic);
            writer.Write(LastChoice);
            writer.Write(TrialUntil);
		}
	}
}
