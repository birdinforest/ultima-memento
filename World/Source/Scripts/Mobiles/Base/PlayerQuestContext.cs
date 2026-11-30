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
		public int FrostAndEmberStage
		{
			get { return _frostAndEmberStage; }
			set
			{
				bool advanced = value > _frostAndEmberStage;
				_frostAndEmberStage = value;
				if (advanced && FrostAndEmberOwner != null)
					Server.Misc.FrostAndEmberAchievements.Sync(FrostAndEmberOwner);
			}
		}
		public bool FrostAndEmberSocietyRoute { get; set; }
		public bool FrostAndEmberSocietyNamedGlenn { get; set; }
		public bool FrostAndEmberShardAwarded { get; set; }
		public bool FrostAndEmberOathsunderClaimed { get; set; }
		public bool FrostAndEmberVindicator { get; set; }
		public bool FrostAndEmberLedgerTitle { get; set; }
		public bool FrostAndEmberSocietyPaymentClaimed { get; set; }

		public void Serialize(GenericWriter writer)
		{
			writer.Write(4);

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
		}
	}
}
