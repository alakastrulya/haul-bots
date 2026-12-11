using System.Collections;
using HaulBots.Networking;
using UnityEngine;

namespace HaulBots.Gameplay
{
    internal sealed class FacilitySound : MonoBehaviour
    {
        private AudioSource effects;
        private AudioSource uiAudio;
        private AudioSource ambience;
        private readonly AudioSource[] stereoSources = new AudioSource[9];
        private FacilityRun facility;
        private AudioClip lightImpact;
        private AudioClip heavyImpact;
        private AudioSource carryMotor;
        private bool hauling;
        private float nextRoomNoise;
        private readonly System.Random roomNoiseRandom = new System.Random();
        private AudioClip playerFall;
        private AudioClip lootFall;
        private AudioClip lowHealth;
        private AudioClip[] roomNoises;
        private AudioClip impact;
        private AudioClip pickup;
        private AudioClip coopLatch;
        private AudioClip newRecord;
        private AudioClip lootBreak;
        private AudioClip deposit;
        private AudioClip quotaReached;
        private AudioClip shiftSucceeded;
        private AudioClip shiftFailed;
        private AudioClip uiClick;
        private AudioClip purchase;
        private AudioClip release;
        private AudioClip blaster;
        private AudioClip boost;
        private AudioClip crewJoined;
        private AudioClip soul;
        private AudioClip explosion;
        private AudioClip[] pings;
        private readonly AudioClip[,] footsteps = new AudioClip[3, 3];
        private int footstepIndex;
        private AudioClip ghostHover;
        private AudioClip stealerCry;
        private AudioClip stealerLaugh;
        private AudioClip steal;
        private AudioClip cargoRattle;
        private AudioClip[] enemyMovement;
        private AudioClip playerDeath;
        private AudioClip oldManShot;
        private AudioClip chargerDash;
        private AudioClip chargerCrash;
        private AudioClip robotHit;
        private AudioClip[] warnings;
        private AudioClip[] enemyDeaths;

        private void Awake()
        {
            facility = GetComponent<FacilityRun>();
            ambience = gameObject.AddComponent<AudioSource>();
            ambience.playOnAwake = false;
            ambience.loop = true;
            ambience.volume = .14f * GamePreferences.BackgroundVolume;
            ambience.clip = Clip("Ventilation");
            ambience.Play();

            effects = gameObject.AddComponent<AudioSource>();
            effects.playOnAwake = false;
            effects.volume = GamePreferences.EffectsVolume;
            GamePreferences.Changed += ApplyMix;
            uiAudio = gameObject.AddComponent<AudioSource>();
            uiAudio.playOnAwake = false;

            impact = Clip("Impact");
            lightImpact = Clip("LightImpact");
            heavyImpact = Clip("HeavyImpact");
            pickup = Clip("LatchClose");
            coopLatch = Clip("CoopLatch");
            newRecord = Clip("NewRecord");
            release = Clip("LatchOpen");
            lootBreak = Clip("GlassBreak");
            deposit = Clip("Deposit");
            quotaReached = Clip("QuotaReached");
            shiftSucceeded = Clip("Extraction");
            shiftFailed = Clip("Defeat");
            uiClick = Clip("UiClick");
            purchase = Clip("Purchase");
            blaster = Clip("Blaster");
            boost = Clip("Boost");
            crewJoined = Clip("CrewJoined");
            soul = Clip("Soul");
            explosion = Resources.Load<AudioClip>("Audio/BangerExplosion");
            effects.PlayOneShot(Clip("ShiftStart"), .42f);
            pings = new[] { Clip("PingHere"), Clip("PingDanger"), Clip("PingHelp") };

            for (int surface = 0; surface < footsteps.GetLength(0); surface++)
            for (int variant = 0; variant < footsteps.GetLength(1); variant++)
                footsteps[surface, variant] = Clip((FloorSurface)surface + "Step" + (variant + 1));

            ghostHover = Clip("GhostWind");
            stealerCry = LoadStealerVoice("StealerCry", 1.5f);
            stealerLaugh = LoadStealerVoice("StealerLaugh", 1.8f);
            steal = Clip("Snatch");
            cargoRattle = Clip("CargoRattle");
            enemyMovement = new[]
            {
                Clip("OldManStep"), null, Clip("ChargerStep"), Clip("BangerStep"), Clip("StealerStep")
            };
            playerDeath = Clip("RobotShutdown");
            oldManShot = Clip("OldManShot");
            chargerDash = Clip("ChargerDash");
            chargerCrash = Clip("WallCrash");
            robotHit = Clip("ArmorHit");
            playerFall = Clip("RobotFall");
            lootFall = Clip("LootFall");
            lowHealth = Clip("LowHealth");
            roomNoises = new[] { Clip("WaterDrop"), Clip("GrilleRattle"), Clip("PipeCreak") };
            ScheduleRoomNoise();

            carryMotor = gameObject.AddComponent<AudioSource>();
            carryMotor.playOnAwake = false;
            carryMotor.loop = true;
            carryMotor.volume = 0f;
            carryMotor.clip = Clip("CarryMotor");

            warnings = new[]
            {
                Clip("OldManWarning"), Clip("SkullHiss"), Clip("ChargerGrowl"),
                Clip("BangerFuse"), Clip("StealerStartle")
            };
            enemyDeaths = new[]
            {
                Clip("OldManDeath"), Clip("SkullDeath"), Clip("ChargerDeath"),
                Clip("BangerDeath"), Clip("StealerDeath")
            };
        }

        private static AudioClip Clip(string name) => Resources.Load<AudioClip>("Audio/Foley/" + name);

        private void ApplyMix()
        {
            effects.volume = GamePreferences.EffectsVolume;
            ambience.volume = .14f * GamePreferences.BackgroundVolume;
            foreach (AudioSource source in stereoSources)
                if (source != null)
                    source.volume = GamePreferences.EffectsVolume;
        }

        private void Update()
        {
            carryMotor.volume = Mathf.MoveTowards(carryMotor.volume, hauling ? .16f * GamePreferences.EffectsVolume : 0f, Time.deltaTime);
            if (carryMotor.volume > 0f && !carryMotor.isPlaying)
                carryMotor.Play();
            else if (carryMotor.volume <= 0f && carryMotor.isPlaying)
                carryMotor.Stop();

            if (Time.time >= nextRoomNoise)
            {
                ambience.PlayOneShot(roomNoises[roomNoiseRandom.Next(roomNoises.Length)], .65f);
                ScheduleRoomNoise();
            }
        }

        private void ScheduleRoomNoise() => nextRoomNoise = Time.time + 12f + (float)roomNoiseRandom.NextDouble() * 12f;

        internal void SetHauling(bool value) => hauling = value;

        internal void PlayPlayerFall(Vector2 position) => PlayAt(playerFall, position, .66f);

        internal void PlayLootFall(Vector2 position) => PlayAt(lootFall, position, .51f);

        internal void PlayLowHealth() => effects.PlayOneShot(lowHealth, .45f);

        internal void PlayImpact(Vector2 position, GrabbableItem.WeightCategory weight, float speed)
        {
            AudioClip clip = weight switch
            {
                GrabbableItem.WeightCategory.Light => lightImpact,
                GrabbableItem.WeightCategory.Heavy => heavyImpact,
                _ => impact
            };
            PlayAt(clip, position, Mathf.Lerp(.12f, .65f, Mathf.InverseLerp(.4f, 7f, speed)));
        }

        internal void PlayStep(Vector2 position, bool running, FloorSurface surface)
        {
            AudioClip clip = footsteps[(int)surface, footstepIndex];
            footstepIndex = (footstepIndex + 1) % footsteps.GetLength(1);
            float gain = running ? .41f : .27f;
            PlayAt(clip, position, surface == FloorSurface.Rug ? gain * .64f : gain);
        }

        internal AudioSource CreateGhostVoice(GameObject owner)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.volume = 0f;
            source.clip = ghostHover;
            return source;
        }

        internal void UpdateGhostVoice(AudioSource source, Vector2 position, float gain, bool chasing)
        {
            source.panStereo = PanAt(position) * .85f;
            source.pitch = Mathf.MoveTowards(source.pitch, chasing ? 1.2f : .88f, Time.fixedDeltaTime);
            float target = gain * (chasing ? .48f : .32f) * GamePreferences.EffectsVolume;
            source.volume = Mathf.MoveTowards(source.volume, target, Time.fixedDeltaTime * 2f);
            if (source.volume > 0f && !source.isPlaying)
                source.Play();
            else if (source.volume <= 0f && source.isPlaying)
                source.Stop();
        }

        internal AudioSource CreateStealerVoice(GameObject owner)
        {
            var source = owner.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.clip = stealerCry;
            return source;
        }

        internal void PlayStealerCry(AudioSource voice, Vector2 position, float gain)
        {
            if (gain <= 0f || voice.clip == null || voice.isPlaying)
                return;

            voice.panStereo = PanAt(position) * .85f;
            voice.volume = gain * .77f * GamePreferences.EffectsVolume;
            voice.Play();
        }

        internal void PlayStealerLaugh(Vector2 position, float gain)
        {
            if (gain > 0f && stealerLaugh != null)
                PlayStereo(stealerLaugh, position, gain * .79f);
        }

        internal void PlayEnemyMovement(EnemyKind kind, bool fast, bool carryingLoot, Vector2 position, float gain)
        {
            if (gain <= 0f || kind == EnemyKind.Skull)
                return;

            PlayStereo(enemyMovement[(int)kind], position, gain * (fast ? .43f : .30f));
            if (carryingLoot)
                PlayStereo(cargoRattle, position, gain * .27f);
        }

        internal void PlaySteal(Vector2 position, float gain)
        {
            if (gain <= 0f)
                return;

            PlayStereo(steal, position, gain * .45f);
        }

        internal void PlayPickup(Vector2 position, bool cooperative) =>
            PlayAt(cooperative ? coopLatch : pickup, position, .55f);

        internal void PlayLootBreak(Vector2 position) => PlayAt(lootBreak, position, .7f);

        internal void PlayDeposit(bool completedQuota)
        {
            if (completedQuota)
                effects.PlayOneShot(quotaReached, .62f);
            else
                effects.PlayOneShot(deposit, .48f);
        }

        internal void PlayShiftEnd(bool succeeded, bool recordBroken = false)
        {
            effects.PlayOneShot(succeeded ? shiftSucceeded : shiftFailed, .68f);
            if (succeeded && recordBroken)
                StartCoroutine(PlayRecordAfterVictory());
        }

        private IEnumerator PlayRecordAfterVictory()
        {
            yield return new WaitForSecondsRealtime(shiftSucceeded.length + .18f);
            effects.PlayOneShot(newRecord, .62f);
        }

        internal void PlayUiClick() => uiAudio.PlayOneShot(uiClick, .55f * GamePreferences.UiVolume);

        internal void PlayPurchase() => effects.PlayOneShot(purchase, .55f);

        internal void PlayRelease(Vector2 position) => PlayAt(release, position, .42f);

        internal void PlayBlaster(Vector2 position) => PlayAt(blaster, position, .7f);

        internal void PlayBoost(Vector2 position) => PlayAt(boost, position, .6f);

        internal void PlayCrewJoined() => effects.PlayOneShot(crewJoined, .55f);

        internal void PlaySoul(Vector2 position) => PlayAt(soul, position, .4f);

        internal void PlayExplosion(Vector2 position)
        {
            if (explosion != null)
                PlayAt(explosion, position, .92f, 20f);
        }

        internal void PlayPing(CrewPingKind kind) => effects.PlayOneShot(pings[(int)kind], .48f);

        internal void PlayOldManShot(Vector2 position) => PlayAt(oldManShot, position, .82f);

        internal void PlayChargerDash(Vector2 position) => PlayAt(chargerDash, position, .7f);

        internal void PlayChargerCrash(Vector2 position) => PlayAt(chargerCrash, position, .82f);

        internal void PlayRobotHit(Vector2 position) => PlayAt(robotHit, position, .65f);

        internal void PlayPlayerDeath() => effects.PlayOneShot(playerDeath, .7f);

        internal void PlayWarning(EnemyKind kind, Vector2 position) =>
            PlayAt(warnings[(int)kind], position, .75f);

        internal void PlayEnemyDeath(EnemyKind kind, Vector2 position) =>
            PlayAt(enemyDeaths[(int)kind], position, .7f);

        private void PlayAt(AudioClip clip, Vector2 position, float volume, float range = 14f)
        {
            float distance = Vector2.Distance(ListenerPosition(), position);
            float gain = volume * Mathf.Clamp01(1f - distance / range);
            if (gain > 0f)
                PlayStereo(clip, position, gain);
        }

        private Vector2 ListenerPosition()
        {
            if (facility != null && facility.ListenerPosition is Vector2 position)
                return position;

            Camera camera = Camera.main;
            return camera != null ? (Vector2)camera.transform.position : Vector2.zero;
        }

        private float PanAt(Vector2 position)
        {
            Camera camera = Camera.main;
            Vector2 right = camera != null ? (Vector2)camera.transform.right : Vector2.right;
            return Mathf.Clamp(Vector2.Dot(position - ListenerPosition(), right) / 6f, -1f, 1f);
        }

        private void PlayStereo(AudioClip clip, Vector2 position, float gain)
        {
            float pan = PanAt(position);
            int index = Mathf.RoundToInt((pan + 1f) * .5f * (stereoSources.Length - 1));
            AudioSource source = stereoSources[index];
            if (source == null)
            {
                source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.volume = GamePreferences.EffectsVolume;
                // Each source retains its pan while one-shots overlap.
                source.panStereo = Mathf.Lerp(-.85f, .85f, (float)index / (stereoSources.Length - 1));
                stereoSources[index] = source;
            }

            source.PlayOneShot(clip, gain);
        }

        private static AudioClip LoadStealerVoice(string name, float duration)
        {
            AudioClip recording = Resources.Load<AudioClip>("Audio/" + name);
            if (recording == null)
                return null;

            int channels = recording.channels;
            var samples = new float[recording.samples * channels];
            if (!recording.GetData(samples, 0))
                return null;

            float peak = 0f;
            foreach (float sample in samples)
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            if (peak <= .0001f)
                return null;

            int first = 0;
            while (first < samples.Length - 1 && Mathf.Abs(samples[first]) < peak * .09f)
                first++;
            int start = Mathf.Max(0, first / channels - recording.frequency / 40);
            int length = Mathf.Min(recording.samples - start, Mathf.RoundToInt(duration * recording.frequency));
            var voice = new float[length];
            float gain = Mathf.Min(2f, .74f / peak);
            for (int frame = 0; frame < length; frame++)
            {
                float mono = 0f;
                for (int channel = 0; channel < channels; channel++)
                    mono += samples[(start + frame) * channels + channel];
                float fadeIn = Mathf.Clamp01(60f * frame / recording.frequency);
                float fadeOut = Mathf.Clamp01(10f * (length - 1 - frame) / recording.frequency);
                voice[frame] = mono * gain * fadeIn * fadeOut / channels;
            }

            var clip = AudioClip.Create(name + " excerpt", length, 1, recording.frequency, false);
            clip.SetData(voice, 0);
            return clip;
        }

        private void OnDestroy()
        {
            GamePreferences.Changed -= ApplyMix;
            Destroy(stealerCry);
            Destroy(stealerLaugh);
        }
    }
}
