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
        }

        private readonly Save save = JsonUtility.FromJson<Save>(PlayerPrefs.GetString(SaveKey, "{}")) ?? new Save();

        public int Level => Mathf.Max(1, save.level);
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

        public FacilityEconomy()
        {
            BoostAvailable = BoostPacked;
            Ammo = BlasterPacked ? BlasterRounds : 0;
        }

        public void SetQuota(int available)
        {
            float share = Mathf.Lerp(0.2f, 0.85f, Mathf.Clamp01((Level - 1) / 6f));
            Quota = Mathf.Min(available, Mathf.CeilToInt(available * share / 50f) * 50);
        }

        public void Deposit(int value)
        {
            if (!Extracted)
                Banked += value;
        }

        public bool Extract()
        {
            if (!QuotaMet || Extracted)
                return false;

            Extracted = true;
            save.credits += Banked;
            save.level = Level + 1;
            save.speedBoost = false;
            save.blasterKit = false;
            Persist();
            return true;
        }

        public bool BuyHull()
        {
            if (!Extracted || HasHull || Credits < HullPrice)
                return false;

            save.credits -= HullPrice;
            save.reinforcedHull = true;
            Persist();
            return true;
        }

        public bool BuyMotor()
        {
            if (!Extracted || HasMotor || Credits < MotorPrice)
                return false;

            save.credits -= MotorPrice;
            save.upgradedMotor = true;
            Persist();
            return true;
        }

        public bool BuyBoost()
        {
            if (!Extracted || BoostPacked || Credits < BoostPrice)
                return false;

            save.credits -= BoostPrice;
            save.speedBoost = true;
            Persist();
            return true;
        }

        public bool BuyBlaster()
        {
            if (!Extracted || BlasterPacked || Credits < BlasterPrice)
                return false;

            save.credits -= BlasterPrice;
            save.blasterKit = true;
            Persist();
            return true;
        }

        public bool UseBoost()
        {
            if (Extracted || !BoostAvailable)
                return false;
            BoostAvailable = false;
            return true;
        }

        public bool UseRound()
        {
            if (Extracted || Ammo == 0)
                return false;
            Ammo--;
            return true;
        }

        private void Persist()
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(save));
            PlayerPrefs.Save();
        }
    }
}
