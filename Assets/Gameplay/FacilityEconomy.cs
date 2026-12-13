using System;
using UnityEngine;

namespace HaulBots.Gameplay
{
    internal sealed class FacilityEconomy
    {
        internal const int HullPrice = 2500;
        internal const int MotorPrice = 3500;
        internal const int BoostPrice = 600;
        internal const int BlasterPrice = 1400;
        internal const int BlasterRounds = 6;
        private const string SaveKey = "HaulBots.FacilityCampaign";

        [Serializable]
        private sealed class Save
        {
            public int credits;
            public int level = 1;
            public bool reinforcedHull;
            public bool upgradedMotor;
            public bool speedBoost;
            public bool blasterKit;
            public bool lost;
            public bool hasFloorSeed;
            public int floorSeed;
            public bool localPartner;
            public int bestFloor;
            public long runMoney;
            public long bestMoney;
        }

        private readonly Save save;

        // Online room shifts use their own wallet and gear, kept only while the same room lasts: purchases
        // made with friends stay in that room and never reach the solo campaign or another room.
        private static string onlineRoom;
        private static Save onlineSave;
        private static bool Online => HaulBots.Networking.CoopShift.IsOnlineShift;

        public int Level => Mathf.Max(1, save.level);
        public int BestFloor => save.bestFloor;
        public long BestMoney => save.bestMoney;
        public bool HasLocalPartner => save.localPartner;
        public int Credits => save.credits;
        public bool HasHull => save.reinforcedHull;
        public bool HasMotor => save.upgradedMotor;
        public bool BoostPacked => save.speedBoost;
        public bool BlasterPacked => save.blasterKit;
        public bool BoostAvailable { get; private set; }
        public int Ammo { get; private set; }
        public int Quota { get; private set; }
        public int Banked { get; private set; }
        public bool QuotaMet => Quota > 0 && Banked >= Quota;
        public bool Extracted { get; private set; }

        public FacilityEconomy(bool retryFloor = false)
        {
            Save previous = ReadSave();
            save = previous.lost && !retryFloor
                ? FreshCampaign(previous)
                : previous;
            save.lost = false;
            BoostAvailable = BoostPacked;
            Ammo = BlasterPacked ? BlasterRounds : 0;
        }

        public int CheckpointFloor(int generatedSeed)
        {
            if (!save.hasFloorSeed)
            {
                save.floorSeed = generatedSeed;
                save.hasFloorSeed = true;
            }

            save.bestFloor = Mathf.Max(save.bestFloor, Level);
            Persist();
            return save.floorSeed;
        }

        public void MarkLost()
        {
            if (save.lost || Extracted)
                return;
            save.lost = true;
            Persist();
        }

        public void AddLocalPartner()
        {
            save.localPartner = true;
            Persist();
        }

        public void SetQuota(int available, float share)
        {
            Quota = Mathf.Min(available, Mathf.CeilToInt(available * share / 50f) * 50);
        }

        public void Deposit(int value)
        {
            if (!Extracted)
                Banked += value;
        }

        public bool BonusPaid { get; private set; }
        public long Payout => BonusPaid ? 2L * Banked : Banked;

        // One economy instance per floor. Banked and records measure actual loot.
        internal bool TryPayAdBonus()
        {
            if (Online || !Extracted || BonusPaid || Banked <= 0) return false;
            BonusPaid = true;
            save.credits = (int)Math.Min(int.MaxValue, (long)save.credits + Banked);
            Persist();
            return true;
        }

        public bool Extract()
        {
            if (!QuotaMet || Extracted)
                return false;

            Extracted = true;
            save.credits = (int)Math.Min(int.MaxValue, (long)save.credits + Banked);
            save.runMoney = Math.Min(long.MaxValue - Banked, save.runMoney) + Banked;
            save.bestMoney = Math.Max(save.bestMoney, save.runMoney);
            if (Level < int.MaxValue)
                save.level = Level + 1;
            save.hasFloorSeed = false;
            save.speedBoost = false;
            save.blasterKit = false;
            Persist();
            return true;
        }

        internal static void ResetSoloCampaign() => WriteSoloSave(FreshCampaign(ReadSoloSave()));

        private static Save FreshCampaign(Save previous) =>
            new Save { bestFloor = previous.bestFloor, bestMoney = previous.bestMoney };

        private static Save ReadSave()
        {
            if (Online)
            {
                string room = HaulBots.Networking.CoopShift.RoomKey;
                if (onlineSave == null || onlineRoom != room)
                {
                    onlineRoom = room;
                    onlineSave = new Save();
                }
                return onlineSave;
            }
            return ReadSoloSave();
        }

        private static Save ReadSoloSave()
        {
            try
            {
                return JsonUtility.FromJson<Save>(PlayerPrefs.GetString(SaveKey, "{}")) ?? new Save();
            }
            catch (ArgumentException)
            {
                return new Save();
            }
        }

        public bool BuyHull()
        {
            if (!Extracted || HasHull || Credits < HullPrice)
                return false;

            save.credits -= HullPrice;
            save.reinforcedHull = true;
            Persist();
            HaulBots.Networking.CoopShift.ReportEconomy("hull");
            return true;
        }

        public bool BuyMotor()
        {
            if (!Extracted || HasMotor || Credits < MotorPrice)
                return false;

            save.credits -= MotorPrice;
            save.upgradedMotor = true;
            Persist();
            HaulBots.Networking.CoopShift.ReportEconomy("motor");
            return true;
        }

        public bool BuyBoost()
        {
            if (!Extracted || BoostPacked || Credits < BoostPrice)
                return false;

            save.credits -= BoostPrice;
            save.speedBoost = true;
            Persist();
            HaulBots.Networking.CoopShift.ReportEconomy("boost");
            return true;
        }

        public bool BuyBlaster()
        {
            if (!Extracted || BlasterPacked || Credits < BlasterPrice)
                return false;

            save.credits -= BlasterPrice;
            save.blasterKit = true;
            Persist();
            HaulBots.Networking.CoopShift.ReportEconomy("blaster");
            return true;
        }

        public bool UseBoost()
        {
            if (Extracted || !BoostAvailable)
                return false;
            BoostAvailable = false;
            HaulBots.Networking.CoopShift.ReportEconomy("use-boost");
            return true;
        }

        public bool UseRound()
        {
            if (Extracted || Ammo == 0)
                return false;
            Ammo--;
            HaulBots.Networking.CoopShift.ReportEconomy("use-round");
            return true;
        }

        private void Persist()
        {
            if (Online)
            {
                onlineSave = save;
                return;
            }
            WriteSoloSave(save);
        }

        private static void WriteSoloSave(Save soloSave)
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(soloSave));
            PlayerPrefs.Save();
        }
    }
}
