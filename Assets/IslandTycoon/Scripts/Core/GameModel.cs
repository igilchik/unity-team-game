using System;
using System.Collections.Generic;

namespace IslandTycoon
{
    /// <summary>
    /// Pure game logic. No rendering, no MonoBehaviour: the view only reads state
    /// and calls the public commands, so every rule is testable.
    /// </summary>
    public class GameModel
    {
        public readonly GameConfig Cfg;
        public GameState S { get; private set; }

        /// <summary>Raised after every change of the game state; the UI refreshes from it.</summary>
        public event Action Changed;
        public event Action WaveStarted;
        /// <summary>No more new guests / requests in this wave.</summary>
        public event Action ArrivalsClosed;
        /// <summary>The wave is over: no new guests and every queue is empty.</summary>
        public event Action WaveEnded;
        /// <summary>Workers of a building changed (need).</summary>
        public event Action<int> WorkersMoved;
        /// <summary>A building received a worker (assigned or moved in); its state is already updated.</summary>
        public event Action<int> BuildingStaffed;
        /// <summary>Coins were added to the player (amount added).</summary>
        public event Action<int> CoinsAdded;
        /// <summary>Energy was added to the player (amount really added).</summary>
        public event Action<int> EnergyAdded;
        /// <summary>Resort Value changed (by how much).</summary>
        public event Action<int> ResortValueChanged;
        /// <summary>The player claimed the rewards of the finished wave.</summary>
        public event Action<WaveReward> RewardsClaimed;
        /// <summary>The resort moved to the next wave and waits for START WAVE.</summary>
        public event Action NextWaveReady;
        /// <summary>A locked area opened (need of its building).</summary>
        public event Action<int> AreaUnlocked;
        /// <summary>A locked area reached its milestone and can be bought (need of its building).</summary>
        public event Action<int> AreaForSale;
        /// <summary>The player bought an area (need of its building).</summary>
        public event Action<int> AreaPurchased;
        /// <summary>A building became one of the active buildings of the resort.</summary>
        public event Action<int> BuildingActivated;
        /// <summary>Guests can ask for a new need from now on (e.g. Relax after the Pool opens).</summary>
        public event Action<int> NeedActivated;

        readonly HashSet<int> _newNeeds = new HashSet<int>();
        /// <summary>A building went one level up (need of the building).</summary>
        public event Action<int> BuildingUpgraded;
        /// <summary>Coins were spent (amount).</summary>
        public event Action<int> CoinsSpent;

        public GameModel(GameConfig cfg)
        {
            Cfg = cfg;
            S = NewState();
        }

        GameState NewState()
        {
            var s = new GameState { coins = Cfg.startCoins, energy = Cfg.startEnergy, stats = NewStats() };
            foreach (var n in Needs.All)
            {
                var plot = Cfg.Plot((int)n);
                s.buildings.Add(new BuildingState
                {
                    need = (int)n,
                    exists = plot != null,
                    unlocked = plot != null && plot.unlockAfterWave == 0,
                });
            }

            // start workers: one by one to the open buildings, the rest stays free
            s.totalWorkers = Math.Max(0, Cfg.island.startWorkers);
            int w = s.totalWorkers;
            while (w > 0)
            {
                bool any = false;
                foreach (var b in s.buildings) if (b.unlocked && w > 0) { b.workers++; w--; any = true; }
                if (!any) break;
            }
            return s;
        }

        /// <summary>Tells the views that the state changed (also after direct edits of S).</summary>
        public void NotifyChanged() => Changed?.Invoke();

        // ------------------------------------------------------------------ queries

        public IslandConfig IC => Cfg.island;
        public GamePhase Phase => S.phase;
        public bool AwaitingWave => S.phase == GamePhase.AwaitingWave;
        public bool WaveActive => S.phase == GamePhase.WaveActive;
        public bool WaveFinishing => S.phase == GamePhase.WaveFinishing;
        /// <summary>A wave is running: guests arrive (WAVE_ACTIVE) or the last ones are served (WAVE_FINISHING).</summary>
        public bool InWave => S.phase == GamePhase.WaveActive || S.phase == GamePhase.WaveFinishing;
        public bool WaveComplete => S.phase == GamePhase.WaveComplete;
        /// <summary>1-based number of the next / current wave.</summary>
        public int WaveNumber => S.waveIndex + 1;
        /// <summary>Number of predefined waves of the game (SCRUM-67).</summary>
        public int TotalWaves => Cfg.WaveCount;
        /// <summary>Config of the current wave.</summary>
        public WaveConfig CurrentWave => Cfg.Wave(S.waveIndex);
        public BuildingState B(int need) => S.buildings[need];
        public BuildingState B(NeedType need) => S.buildings[(int)need];
        public bool Exists(int need) => B(need).exists;
        public PlotConfig Plot(int need) => Cfg.Plot(need);

        /// <summary>Guests can ask for the need now: the need type is implemented and its building is open.</summary>
        public bool IsNeedActive(int need) => Cfg.Need(need).enabled && B(need).exists && B(need).unlocked;

        // ------------------------------------------------------------------ areas

        /// <summary>State of the area of a building (SCRUM-126). An island without the plot counts as locked.</summary>
        public AreaState Area(int need) => B(need).exists && B(need).unlocked ? AreaState.Unlocked : AreaState.Locked;

        /// <summary>The area of the building exists on the island but is still locked.</summary>
        public bool IsAreaLocked(int need) => B(need).exists && !B(need).unlocked;

        /// <summary>Wave the player must complete to open the area (0 = open from the start), SCRUM-127.</summary>
        public int MilestoneWave(int need)
        {
            var plot = Cfg.Plot(need);
            return plot == null ? 0 : Math.Max(0, plot.unlockAfterWave);
        }

        /// <summary>The progress milestone of the area is reached: enough waves are completed.</summary>
        public bool MilestoneReached(int need) => B(need).exists && CompletedWaves >= MilestoneWave(need);

        /// <summary>Waves still to complete before the milestone (0 when reached).</summary>
        public int WavesToMilestone(int need) => Math.Max(0, MilestoneWave(need) - CompletedWaves);

        /// <summary>Text of the milestone for the player, e.g. "complete wave 3 (2/3)".</summary>
        public string MilestoneText(int need)
        {
            int w = MilestoneWave(need);
            if (w <= 0) return "Open from the start";
            return MilestoneReached(need) ? $"wave {w} completed" : $"complete wave {w} ({Math.Min(CompletedWaves, w)}/{w})";
        }

        /// <summary>
        /// SCRUM-128: opens every locked area whose progress milestone is reached. Called when a wave is
        /// completed (the area opens right then) and again when the next wave is prepared.
        /// Returns the areas opened now.
        /// </summary>
        public List<int> UnlockReachedAreas()
        {
            var opened = new List<int>();
            foreach (var b in S.buildings)
            {
                if (!IsAreaLocked(b.need) || b.forSale || !MilestoneReached(b.need)) continue;
                opened.Add(b.need);
                if (AreaPrice(b.need) > 0)
                {
                    b.forSale = true;          // SCRUM-133: a paid area waits for the player to buy it
                    AreaForSale?.Invoke(b.need);
                    continue;
                }
                b.unlocked = true;
                AreaUnlocked?.Invoke(b.need);
                ActivateNeed(b.need);   // free areas activate their need at once too
            }
            return opened;
        }

        /// <summary>
        /// SCRUM-134: a bought building (the Pool) joins the active buildings: open, level 1, and a free
        /// worker goes there at once if the resort has one.
        /// </summary>
        void AddToActiveBuildings(int need)
        {
            var b = B(need);
            b.forSale = false;
            b.unlocked = true;
            b.level = Math.Max(1, b.level);
            if (FreeWorkers > 0 && b.workers == 0) b.workers++;
            BuildingActivated?.Invoke(need);
            ActivateNeed(need);
        }

        /// <summary>
        /// SCRUM-135: the need of a newly opened building (Relax for the Pool) becomes active: guests of
        /// the next wave can ask for it. It counts as new until the first wave with it is completed.
        /// </summary>
        void ActivateNeed(int need)
        {
            if (!IsNeedActive(need)) return;   // e.g. a need disabled in the config
            _newNeeds.Add(need);
            NeedActivated?.Invoke(need);
        }

        /// <summary>The need was activated recently and its first wave is not completed yet.</summary>
        public bool IsNewNeed(int need) => _newNeeds.Contains(need);

        /// <summary>Buildings that serve guests now (open), in NeedType order.</summary>
        public List<int> ActiveBuildings()
        {
            var list = new List<int>();
            for (int n = 0; n < Needs.Count; n++) if (B(n).exists && B(n).unlocked) list.Add(n);
            return list;
        }

        /// <summary>Coins the area costs (0 = it opens by itself), SCRUM-133.</summary>
        public int AreaPrice(int need)
        {
            var plot = Cfg.Plot(need);
            return plot == null ? 0 : Math.Max(0, plot.price);
        }

        /// <summary>The area reached its milestone and waits to be bought.</summary>
        public bool IsAreaForSale(int need) => B(need).exists && B(need).forSale && !B(need).unlocked;

        /// <summary>The player can buy the area now (it is for sale and he has the coins).</summary>
        public bool CanBuyArea(int need) => IsAreaForSale(need) && S.coins >= AreaPrice(need);

        /// <summary>
        /// SCRUM-133: buys an area for Coins (e.g. the Pool after Wave 3). The price is taken and the
        /// area opens. Refused, with nothing changed, when it is not for sale or coins are missing.
        /// </summary>
        public bool BuyArea(int need)
        {
            if (!CanBuyArea(need) || !SpendCoins(AreaPrice(need))) return false;
            AddToActiveBuildings(need);
            AreaPurchased?.Invoke(need);
            AreaUnlocked?.Invoke(need);
            UpdateForecast();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Areas of the island that are still locked.</summary>
        public List<int> LockedAreas()
        {
            var list = new List<int>();
            for (int n = 0; n < Needs.Count; n++) if (IsAreaLocked(n)) list.Add(n);
            return list;
        }

        /// <summary>Workers working in some building.</summary>
        public int AssignedWorkers { get { int n = 0; foreach (var b in S.buildings) n += b.workers; return n; } }

        /// <summary>Workers waiting for a job (standing by the pier).</summary>
        public int FreeWorkers => S.totalWorkers - AssignedWorkers;

        public int Workers(int need) => B(need).workers;

        /// <summary>An open building with nobody working in it (e.g. after its worker was moved away).</summary>
        public bool IsUnstaffed(int need) => B(need).exists && B(need).unlocked && B(need).workers == 0;

        /// <summary>Open buildings without a worker.</summary>
        public int UnstaffedBuildings
        {
            get { int n = 0; for (int i = 0; i < S.buildings.Count; i++) if (IsUnstaffed(i)) n++; return n; }
        }

        // ------------------------------------------------------------------ building levels

        /// <summary>Highest building level (SCRUM-110).</summary>
        public int MaxLevel => Math.Max(1, Cfg.maxBuildingLevel);

        /// <summary>Current level of a building, 1..MaxLevel (0 for a building the island does not have).</summary>
        public int Level(int need) => B(need).exists ? Math.Max(1, Math.Min(B(need).level, MaxLevel)) : 0;

        /// <summary>The building already has the highest level.</summary>
        public bool IsMaxLevel(int need) => Level(need) >= MaxLevel;

        /// <summary>
        /// Coins for the next level of a building (SCRUM-111): upgradeCostBase of its need times the
        /// multiplier of the current level. -1 when there is no next level (highest level or no building).
        /// </summary>
        public int UpgradeCost(int need)
        {
            if (!B(need).exists || IsMaxLevel(need)) return -1;
            var mult = Cfg.upgradeCostMultiplier;
            float k = mult == null || mult.Length == 0 ? 1f : mult[Math.Min(Level(need) - 1, mult.Length - 1)];
            return Math.Max(1, (int)Math.Round(Math.Max(0, Cfg.Need(need).upgradeCostBase) * k));
        }

        /// <summary>The player has enough Coins for the next level of the building (SCRUM-112).</summary>
        public bool HasCoinsForUpgrade(int need)
        {
            int cost = UpgradeCost(need);
            return cost > 0 && S.coins >= cost;
        }

        /// <summary>Coins still missing for the next level (0 when the player can pay it).</summary>
        public int CoinsMissingForUpgrade(int need)
        {
            int cost = UpgradeCost(need);
            return cost <= 0 ? 0 : Math.Max(0, cost - S.coins);
        }

        /// <summary>
        /// The building can be upgraded now: it is open, not at the highest level and the player
        /// has enough Coins.
        /// </summary>
        public bool CanUpgrade(int need) => B(need).exists && B(need).unlocked && !IsMaxLevel(need) && HasCoinsForUpgrade(need);

        /// <summary>Why a building cannot be upgraded (null when it can).</summary>
        public string UpgradeBlockReason(int need)
        {
            if (!B(need).exists) return "No building here";
            if (!B(need).unlocked) return "Area is locked";
            if (IsMaxLevel(need)) return "Highest level";
            int missing = CoinsMissingForUpgrade(need);
            return missing > 0 ? $"Not enough coins ({missing} missing)" : null;
        }

        /// <summary>
        /// Upgrade of a building (SCRUM-113): checks CanUpgrade, takes the price from the player's Coins
        /// and only then raises the level. Nothing changes when the check fails.
        /// </summary>
        public bool Upgrade(int need)
        {
            if (!CanUpgrade(need)) return false;
            int cost = UpgradeCost(need);
            if (!SpendCoins(cost)) return false;
            RaiseLevel(need);
            UpdateNeedProcessing(need);   // faster service and free slots count at once
            BuildingUpgraded?.Invoke(need);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Takes Coins from the player; refused (nothing taken) when he has fewer.</summary>
        public bool SpendCoins(int amount)
        {
            if (amount <= 0 || S.coins < amount) return false;
            S.coins -= amount;
            CoinsSpent?.Invoke(amount);
            return true;
        }

        /// <summary>
        /// SCRUM-119: building recommended for an upgrade, -1 when none can be upgraded.
        /// Candidates are open buildings below the highest level. Each gets a score from the last wave
        /// (lost guests count most, then slow service) plus the demand of the coming wave; the highest
        /// score wins, a tie goes to the cheaper upgrade.
        /// </summary>
        public int SuggestedUpgrade()
        {
            var last = LastResult;
            var forecast = CurrentForecast;
            int best = -1;
            float bestScore = float.MinValue;
            for (int n = 0; n < Needs.Count; n++)
            {
                var b = B(n);
                if (!b.exists || !b.unlocked || IsMaxLevel(n)) continue;
                float score = UpgradeScore(n, last, forecast);
                if (best < 0 || score > bestScore + 0.0001f
                    || (Math.Abs(score - bestScore) <= 0.0001f && UpgradeCost(n) < UpgradeCost(best)))
                {
                    best = n;
                    bestScore = score;
                }
            }
            return best;
        }

        /// <summary>How much a building needs an upgrade: problems of the last wave + demand of the next one.</summary>
        float UpgradeScore(int need, WaveResult last, WaveForecast forecast)
        {
            float score = 0;
            if (last != null && need < last.stats.Count)
            {
                var st = last.stats[need];
                score += st.failed * 3f;                         // lost guests
                score += (1f - st.AvgScore) * st.requested;      // slow service
            }
            if (forecast != null) score += forecast.Requests(need) * 0.5f;   // guests of the coming wave
            return score;
        }

        /// <summary>Why a building is recommended (for the suggestion screen).</summary>
        public string SuggestionReason(int need)
        {
            var last = LastResult;
            if (last != null && need >= 0 && need < last.stats.Count)
            {
                var st = last.stats[need];
                if (st.failed > 0) return st.failed == 1 ? "1 guest left without service last wave" : $"{st.failed} guests left without service last wave";
                if (st.requested > 0 && st.AvgScore < Cfg.goodServiceScore) return "Guests waited too long last wave";
            }
            int next = CurrentForecast.Requests(need);
            return next > 0 ? $"{next} requests expected next wave" : "Make it ready for busier waves";
        }

        /// <summary>Raises a building one level (no checks, no cost). Returns false at the highest level.</summary>
        protected bool RaiseLevel(int need)
        {
            var b = B(need);
            if (!b.exists || IsMaxLevel(need)) return false;
            b.level = Level(need) + 1;
            return true;
        }

        // ------------------------------------------------------------------ building performance

        /// <summary>Speed of a building without a worker, relative to the normal speed (SCRUM-88).</summary>
        public float NoWorkerSpeed => Math.Max(0.05f, Math.Min(1f, Cfg.noWorkerFactor));

        /// <summary>
        /// Speed of a building with the given number of workers (SCRUM-89): one worker = normal speed 1,
        /// every further worker adds extraWorkerBonus (2 workers = 1.5, 3 workers = 2 with the default 0.5).
        /// </summary>
        public float WorkerSpeed(int workers) =>
            workers <= 0 ? NoWorkerSpeed : 1f + Math.Max(0f, Cfg.extraWorkerBonus) * (workers - 1);

        /// <summary>
        /// Service speed multiplier of a building: 1 = normal. A building left without a worker
        /// keeps working, but only at NoWorkerSpeed; more workers make it faster.
        /// </summary>
        public float Speed(int need)
        {
            var b = B(need);
            if (!b.exists || !b.unlocked) return 0f;
            return WorkerSpeed(b.workers) * LevelSpeed(need);
        }

        /// <summary>Speed multiplier of the building's level (SCRUM-114): 1.0, 1.35, 1.75 by default.</summary>
        public float LevelSpeed(int need) => LevelSpeedAt(Level(need));

        /// <summary>Speed multiplier of a level (1-based).</summary>
        public float LevelSpeedAt(int level)
        {
            var a = Cfg.levelSpeed;
            if (a == null || a.Length == 0) return 1f;
            return Math.Max(0.1f, a[Math.Max(0, Math.Min(level - 1, a.Length - 1))]);
        }

        /// <summary>Guests served at once at a level (1-based).</summary>
        public int SlotsAt(int level)
        {
            var a = Cfg.levelCapacity;
            int cap = a == null || a.Length == 0 ? 1 : Math.Max(1, a[Math.Max(0, Math.Min(level - 1, a.Length - 1))]);
            return Math.Max(1, Cfg.serviceSlots) * cap;
        }

        /// <summary>Guests the building serves at the same time (SCRUM-114): serviceSlots x capacity of its level.</summary>
        public int Slots(int need) => SlotsAt(Level(need));

        /// <summary>
        /// Seconds one guest is served at the building right now: baseServiceTime / Speed (SCRUM-90).
        /// Infinite for a closed building.
        /// </summary>
        public float ServiceTime(int need)
        {
            float speed = Speed(need);
            return speed <= 0 ? float.PositiveInfinity : Math.Max(0.1f, Cfg.Need(need).baseServiceTime) / speed;
        }

        /// <summary>
        /// Seconds until the building finishes the guest it serves now, at its current speed (0 = nobody in service).
        /// A guest keeps the progress made so far when workers move: only the rest goes at the new speed (SCRUM-91).
        /// </summary>
        public float ServiceLeft(int need)
        {
            float left = 0;
            foreach (var g in S.guests)
                if (g.stage == GuestStage.InService && g.CurrentNeed == need)
                    left = Math.Max(left, (1f - g.progress) * ServiceTime(need));
            return left;
        }

        /// <summary>
        /// Rough wait of a guest joining the queue now: the current service plus everybody ahead of him,
        /// recomputed from the workers the building has right now.
        /// </summary>
        public float EstimatedWait(int need)
        {
            if (Speed(need) <= 0) return float.PositiveInfinity;
            return ServiceLeft(need) + QueueCount(need) * ServiceTime(need) / Slots(need);
        }

        /// <summary>
        /// Requests of a building after its workers changed (SCRUM-91): guests in service keep their progress
        /// and continue at the new speed, waiting guests fill free slots at once, the live satisfaction follows.
        /// </summary>
        void UpdateNeedProcessing(int need)
        {
            if (!InWave) return;
            foreach (var g in S.guests)
                if (g.CurrentNeed == need && g.stage == GuestStage.InService) g.progress = Math.Max(0f, Math.Min(1f, g.progress));
            FillServiceSlots(need);
            S.satisfaction = LiveSatisfaction();
        }

        /// <summary>Aggregated numbers of one need in the current wave.</summary>
        public NeedStats Stats(int need) => S.stats[need];

        /// <summary>Guests waiting in the queue of a building.</summary>
        public int QueueCount(int need)
        {
            int n = 0;
            foreach (var g in S.guests) if (g.stage == GuestStage.Queued && g.CurrentNeed == need) n++;
            return n;
        }

        /// <summary>Guests being served by a building right now.</summary>
        public int InServiceCount(int need)
        {
            int n = 0;
            foreach (var g in S.guests) if (g.stage == GuestStage.InService && g.CurrentNeed == need) n++;
            return n;
        }

        /// <summary>Longest wait in the queue of a building as a part of the guest patience (0..1+).</summary>
        public float LongestWaitFraction(int need)
        {
            float w = 0;
            foreach (var g in S.guests)
                if (g.stage == GuestStage.Queued && g.CurrentNeed == need) w = Math.Max(w, g.waited / Math.Max(0.1f, Cfg.patience));
            return w;
        }

        /// <summary>
        /// Bottleneck: during a wave the queue at the building is too long or a guest
        /// has been waiting too long. The player should send a worker there.
        /// </summary>
        public bool IsBottleneck(int need) =>
            InWave && IsNeedActive(need) &&
            (QueueCount(need) >= Cfg.bottleneckQueue || LongestWaitFraction(need) > Cfg.bottleneckWaitFraction);

        // ------------------------------------------------------------------ satisfaction

        /// <summary>
        /// Score of one request served after waiting <paramref name="waited"/> seconds in the queue:
        /// 1 when served fast, falling to lateScore when the guest almost ran out of patience.
        /// </summary>
        public float RequestScore(float waited)
        {
            float pat = Math.Max(0.1f, Cfg.patience);
            float fast = pat * Cfg.fastServeFraction;
            if (waited <= fast) return 1f;
            float t = Math.Min(1f, (waited - fast) / Math.Max(0.01f, pat - fast));
            return 1f + (Cfg.lateScore - 1f) * t;
        }

        /// <summary>
        /// Wave Satisfaction 0..100: average score of the requests resolved so far (100 when none yet).
        /// Served requests count with their score, failed ones (guest lost patience) with 0.
        /// </summary>
        public float WaveSatisfaction()
        {
            float score = 0; int resolved = 0;
            foreach (var st in S.stats) { score += st.score; resolved += st.Resolved; }
            return resolved == 0 ? 100f : 100f * score / resolved;
        }

        /// <summary>
        /// Live Wave Satisfaction 0..100 during the wave: served requests plus the guests waiting
        /// right now, scored by how long they have waited so far. It drops while queues grow.
        /// </summary>
        public float LiveSatisfaction()
        {
            float score = 0; int count = 0;
            foreach (var st in S.stats) { score += st.score; count += st.Resolved; }
            foreach (var g in S.guests)
            {
                if (g.stage != GuestStage.Queued && g.stage != GuestStage.InService) continue;
                score += RequestScore(g.waited);
                count++;
            }
            return count == 0 ? 100f : 100f * score / count;
        }

        /// <summary>Final rating of the completed wave, 0..3 stars (SCRUM-95). 0 while no wave is complete.</summary>
        public int WaveStars => WaveComplete ? Cfg.Stars(S.satisfaction) : 0;

        /// <summary>
        /// Rewards of the completed wave (SCRUM-97, calculation SCRUM-102 in RewardCalculator).
        /// Empty while no wave is complete; added to the resort when the player claims them.
        /// </summary>
        public WaveReward WaveRewards() =>
            WaveComplete ? RewardCalculator.Calculate(Cfg, S.stats, S.satisfaction, S.waveIndex) : new WaveReward();

        // ------------------------------------------------------------------ player resources

        /// <summary>
        /// Adds Coins to the current state of the player (SCRUM-103). Only positive amounts are added;
        /// returns how many coins were added.
        /// </summary>
        public int AddCoins(int amount)
        {
            if (amount <= 0) return 0;
            S.coins = (int)Math.Min((long)S.coins + amount, int.MaxValue);
            CoinsAdded?.Invoke(amount);
            Changed?.Invoke();
            return amount;
        }

        /// <summary>Most Energy the player can hold (at least the start Energy).</summary>
        public int MaxEnergy => Math.Max(Cfg.maxEnergy, Cfg.startEnergy);

        /// <summary>
        /// SCRUM-178: Energy the player really gets from an amount now: capped by the space left up to MaxEnergy
        /// (29/30 + 3 = +1, 30/30 + 3 = +0).
        /// </summary>
        public int EnergyToReceive(int amount) => amount <= 0 ? 0 : Math.Max(0, Math.Min(amount, MaxEnergy - S.energy));

        /// <summary>
        /// Adds Energy to the current state of the player (SCRUM-104), up to MaxEnergy.
        /// Returns how much was really added (0 when the player is already full).
        /// </summary>
        public int AddEnergy(int amount)
        {
            if (amount <= 0) return 0;
            int before = S.energy;
            S.energy = Math.Max(before, Math.Min(MaxEnergy, before + amount));
            int added = S.energy - before;
            if (added <= 0) return 0;
            EnergyAdded?.Invoke(added);
            Changed?.Invoke();
            return added;
        }

        /// <summary>
        /// Updates the Resort Value of the player by delta (SCRUM-105). It never drops below 0.
        /// Returns the real change.
        /// </summary>
        public int AddResortValue(int delta)
        {
            if (delta == 0) return 0;
            int before = S.resortValue;
            long v = (long)before + delta;
            S.resortValue = (int)Math.Max(0, Math.Min(v, int.MaxValue));
            int change = S.resortValue - before;
            if (change == 0) return 0;
            ResortValueChanged?.Invoke(change);
            Changed?.Invoke();
            return change;
        }

        /// <summary>There is a finished wave whose rewards were not taken yet.</summary>
        public bool CanClaimRewards => WaveComplete && LastResult != null && !LastResult.rewardsClaimed;

        /// <summary>The rewards of the last finished wave were already taken.</summary>
        public bool RewardsAlreadyClaimed => LastResult != null && LastResult.rewardsClaimed;

        /// <summary>
        /// Claim Rewards (SCRUM-106): adds the rewards of the finished wave (from its result snapshot)
        /// to the player: Coins, Energy and Resort Value. Refused while no wave is complete.
        /// SCRUM-107: the same reward can be taken only once; the result is marked as claimed
        /// before anything is added, so a second call (double tap, event loop) gets nothing.
        /// </summary>
        public bool ClaimRewards()
        {
            if (!CanClaimRewards) return false;
            LastResult.rewardsClaimed = true;
            var r = LastResult.reward;
            AddCoins(r.coins);
            AddEnergy(r.energy);
            AddResortValue(r.resortValue);
            RewardsClaimed?.Invoke(r);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Total of a reward, for quick checks (empty reward = 0).</summary>
        public static int RewardTotal(WaveReward r) => r.coins + r.energy + r.resortValue;

        /// <summary>The need was requested in the finished wave and its guests were served well (SCRUM-98).</summary>
        public bool ServiceWorkedWell(int need) => WorkedWell(Stats(need));

        /// <summary>The numbers of one service show it worked well: requested, nobody lost, good average score.</summary>
        public bool WorkedWell(NeedStats st) => st != null && st.requested > 0 && st.failed == 0 && st.AvgScore >= Cfg.goodServiceScore;

        /// <summary>The need was requested in the finished wave but its guests waited too long or left (SCRUM-99).</summary>
        public bool ServiceNeedsImprovement(int need) => Stats(need).requested > 0 && !ServiceWorkedWell(need);

        /// <summary>Why a service needs improvement: lost guests first, otherwise slow service.</summary>
        public string ImprovementReason(int need) => ImprovementReason(Stats(need));

        public static string ImprovementReason(NeedStats st)
        {
            if (st != null && st.failed > 0) return st.failed == 1 ? "1 guest lost" : $"{st.failed} guests lost";
            return "slow service";
        }

        /// <summary>Results of the last finished wave; null before the first wave ends (SCRUM-100).</summary>
        public WaveResult LastResult { get; private set; }

        /// <summary>Takes the snapshot of the wave that just reached WAVE_COMPLETE.</summary>
        WaveResult MakeResult()
        {
            var r = new WaveResult
            {
                wave = WaveNumber,
                satisfaction = S.satisfaction,
                stars = WaveStars,
                reward = WaveRewards(),
            };
            foreach (var st in S.stats)
                r.stats.Add(new NeedStats { requested = st.requested, served = st.served, failed = st.failed, score = st.score });
            return r;
        }

        /// <summary>One word for a rating.</summary>
        public static string RatingWord(int stars) =>
            stars >= 3 ? "EXCELLENT!" : stars == 2 ? "GOOD JOB!" : stars == 1 ? "NOT BAD" : "GUESTS WERE UNHAPPY";

        /// <summary>Guests of the wave that have not arrived yet (0 once the arrivals are closed).</summary>
        public int GuestsToCome => S.arrivalsOpen ? S.plans.Count - S.nextPlan : 0;

        /// <summary>
        /// Requests of one need still waiting to be resolved in this wave: guests on the way,
        /// in the queue or in service, their later needs, and guests that have not arrived yet.
        /// </summary>
        public int RemainingRequests(int need)
        {
            int n = 0;
            foreach (var g in S.guests)
            {
                if (g.stage == GuestStage.Leaving || g.stage == GuestStage.Done) continue;
                for (int k = g.index; k < g.needs.Count; k++) if (g.needs[k] == need) n++;
            }
            if (S.arrivalsOpen)
                for (int i = S.nextPlan; i < S.plans.Count; i++)
                    foreach (var x in S.plans[i].needs) if (x == need) n++;
            return n;
        }

        /// <summary>All requests of the wave still waiting to be resolved.</summary>
        public int RemainingRequests()
        {
            int n = 0;
            for (int i = 0; i < Needs.Count; i++) n += RemainingRequests(i);
            return n;
        }

        /// <summary>Requests standing in the queues right now (not yet in service).</summary>
        public int QueuedRequests()
        {
            int n = 0;
            for (int i = 0; i < Needs.Count; i++) n += QueueCount(i);
            return n;
        }

        /// <summary>New guests can still arrive in this wave.</summary>
        public bool ArrivalsOpen => S.arrivalsOpen;

        /// <summary>Everybody arrived and every request was served.</summary>
        public bool AllGuestsDone => (InWave || WaveComplete) && GuestsToCome == 0 && RemainingRequests() == 0;

        public int OpenBuildings
        {
            get { int n = 0; foreach (var b in S.buildings) if (b.exists && b.unlocked) n++; return n; }
        }
    

        // ------------------------------------------------------------------ workers

        /// <summary>
        /// Workers can be moved while the player prepares the resort (AWAITING_WAVE)
        /// and also during an active wave, to react to bottlenecks. Moves are instant and free.
        /// </summary>
        public bool CanMoveWorkers => S.phase == GamePhase.AwaitingWave || InWave;

        /// <summary>Coins one worker move costs. 0 by design: moving workers is free.</summary>
        public int MoveCost => Math.Max(0, Cfg.workerMoveCost);

        /// <summary>The player has the coins for one move.</summary>
        public bool CanAffordMove => S.coins >= MoveCost;

        /// <summary>Pays for one move (nothing with the default cost of 0).</summary>
        bool PayMove()
        {
            if (!CanAffordMove) return false;
            S.coins -= MoveCost;
            return true;
        }

        /// <summary>Puts a free worker into an open building.</summary>
        public bool AssignWorker(int need) => MoveWorker(need, +1);

        /// <summary>Takes a worker out of a building; he becomes free.</summary>
        public bool UnassignWorker(int need) => MoveWorker(need, -1);

        /// <summary>
        /// delta &gt; 0: a free worker goes to the building, delta &lt; 0: a worker leaves it.
        /// One worker per call; locked buildings take no workers.
        /// </summary>
        public bool MoveWorker(int need, int delta)
        {
            if (!CanMoveWorkers) return false;
            if (need < 0 || need >= S.buildings.Count || delta == 0) return false;
            var b = B(need);
            if (!b.exists || !b.unlocked) return false;
            if (delta > 0 && FreeWorkers <= 0) return false;
            if (delta < 0 && b.workers <= 0) return false;
            if (!PayMove()) return false;
            b.workers += delta > 0 ? 1 : -1;
            UpdateNeedProcessing(need);
            WorkersMoved?.Invoke(need);
            if (delta > 0) UpdateNewBuilding(need);
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// + in the middle of a wave: a free worker if there is one, otherwise the worker
        /// is taken from the building with the most workers.
        /// </summary>
        public bool PullWorker(int need)
        {
            if (!CanMoveWorkers || need < 0 || need >= S.buildings.Count || !B(need).unlocked) return false;
            if (FreeWorkers > 0) return MoveWorker(need, +1);
            int donor = -1, most = 0;
            foreach (var b in S.buildings)
                if (b.need != need && b.workers > most) { most = b.workers; donor = b.need; }
            return donor >= 0 && TransferWorker(donor, need);
        }

        /// <summary>
        /// Moves one worker straight from one building to another, instantly: no walking time,
        /// the new building has the worker in the same moment. Allowed before and during a wave.
        /// </summary>
        public bool TransferWorker(int from, int to)
        {
            if (!CanTransfer(from, to) || !PayMove()) return false;
            B(from).workers--;
            B(to).workers++;
            UpdateNeedProcessing(from);
            UpdateNeedProcessing(to);
            WorkersMoved?.Invoke(from);
            WorkersMoved?.Invoke(to);
            UpdateNewBuilding(to);
            Changed?.Invoke();
            return true;
        }

        /// <summary>A worker of building <paramref name="from"/> can go to building <paramref name="to"/> now.</summary>
        public bool CanTransfer(int from, int to)
        {
            if (!CanMoveWorkers || !CanAffordMove || from == to) return false;
            if (from < 0 || to < 0 || from >= S.buildings.Count || to >= S.buildings.Count) return false;
            var a = B(from); var b = B(to);
            return a.exists && b.exists && b.unlocked && a.workers > 0;
        }

        /// <summary>Some worker could come to the building now (free or from another building).</summary>
        public bool CanPullWorker(int need) =>
            CanMoveWorkers && CanAffordMove && B(need).unlocked && (FreeWorkers > 0 || AssignedWorkers - B(need).workers > 0);

        // ------------------------------------------------------------------ guest needs

        /// <summary>
        /// Guests of a wave and their needs, from the config of that wave. Only active needs are used.
        /// Deterministic per wave, so the same wave always brings the same guests.
        /// </summary>
        public List<GuestPlan> GeneratePlans(int waveIndex)
        {
            var wc = Cfg.Wave(waveIndex);
            var rnd = new System.Random(1000 + waveIndex * 7919);
            var plans = new List<GuestPlan>();
            var active = new List<int>();
            foreach (var n in Needs.All) if (IsNeedActive((int)n)) active.Add((int)n);
            if (active.Count == 0) return plans;

            int guests = Math.Max(1, wc.guests);
            for (int i = 0; i < guests; i++)
            {
                var p = new GuestPlan { time = i * wc.spacing, skin = rnd.Next(0, 6) };
                int count = Math.Max(1, Math.Min(rnd.Next(wc.minNeeds, wc.maxNeeds + 1), active.Count));
                var pool = new List<int>(active);
                for (int k = 0; k < count; k++)
                {
                    float total = 0;
                    foreach (var n in pool) total += Weight(wc, n);
                    float r = (float)rnd.NextDouble() * total;
                    int pick = pool[pool.Count - 1];
                    foreach (var n in pool) { r -= Weight(wc, n); if (r <= 0) { pick = n; break; } }
                    p.needs.Add(pick);
                    pool.Remove(pick);
                }
                plans.Add(p);
            }
            return plans;
        }

        float Weight(WaveConfig wc, int need)
        {
            float w = wc.weights != null && need < wc.weights.Length ? wc.weights[need] : 1f;
            return Math.Max(0.01f, w * Cfg.Need(need).weight);
        }

        static List<NeedStats> NewStats()
        {
            var l = new List<NeedStats>();
            for (int i = 0; i < Needs.Count; i++) l.Add(new NeedStats());
            return l;
        }

        // ------------------------------------------------------------------ wave

        /// <summary>
        /// Forecast of a 0-based wave (SCRUM-28) for the buildings open now. The game generates the
        /// same plan when the wave starts, so the numbers are the real ones.
        /// </summary>
        public WaveForecast Forecast(int waveIndex) => WaveForecast.FromPlans(waveIndex, GeneratePlans(Math.Max(0, waveIndex)));

        /// <summary>The forecast shown to the player changed (new wave, new open area).</summary>
        public event Action<WaveForecast> ForecastUpdated;

        WaveForecast _forecast;
        int _forecastKey = -1;

        /// <summary>
        /// Forecast of the wave the resort is waiting for (SCRUM-31). It follows the current wave:
        /// computed again when the wave number or the set of open buildings changes, otherwise cached.
        /// </summary>
        public WaveForecast CurrentForecast
        {
            get
            {
                int key = ForecastKey();
                if (_forecast == null || key != _forecastKey)
                {
                    _forecast = Forecast(S.waveIndex);
                    _forecastKey = key;
                }
                return _forecast;
            }
        }

        /// <summary>Wave number + open buildings: the forecast changes only when one of them does.</summary>
        int ForecastKey()
        {
            int mask = 0;
            for (int n = 0; n < Needs.Count; n++) if (IsNeedActive(n)) mask |= 1 << n;
            return S.waveIndex * 64 + mask;
        }

        /// <summary>Recomputes the forecast for the current wave and tells the UI.</summary>
        void UpdateForecast()
        {
            _forecast = null;
            ForecastUpdated?.Invoke(CurrentForecast);
        }

        /// <summary>Waves the player has finished.</summary>
        public int CompletedWaves => WaveComplete ? S.waveIndex + 1 : S.waveIndex;

        /// <summary>
        /// The finished wave can be left: it is complete and its rewards were claimed
        /// (so no reward is lost by moving on).
        /// </summary>
        public bool CanGoToNextWave => WaveComplete && (LastResult == null || LastResult.rewardsClaimed);

        /// <summary>
        /// SCRUM-70: WAVE_COMPLETE -> AWAITING_WAVE of the next wave. The wave counter goes up, the
        /// data of the old wave is cleared and areas whose unlockAfterWave is reached open.
        /// Workers stay where the player put them.
        /// </summary>
        public bool NextWave()
        {
            if (!CanGoToNextWave) return false;
            S.waveIndex++;
            S.phase = GamePhase.AwaitingWave;
            S.guests.Clear();
            S.plans.Clear();
            S.nextPlan = 0;
            S.arrivalsOpen = false;
            S.waveTime = 0;
            S.satisfaction = 100f;
            S.stats = NewStats();
            UnlockReachedAreas();
            UpdateForecast();   // SCRUM-31: the forecast follows the new wave and the opened areas
            NextWaveReady?.Invoke();
            Changed?.Invoke();
            return true;
        }

        /// <summary>A wave can be started only while the resort is in AWAITING_WAVE.</summary>
        public bool CanStartWave => S.phase == GamePhase.AwaitingWave;

        /// <summary>Moves the resort from AWAITING_WAVE into an active wave. Refused in any other state.</summary>
        public bool StartWave()
        {
            if (!CanStartWave) return false;
            S.plans = GeneratePlans(S.waveIndex);
            S.stats = NewStats();
            foreach (var p in S.plans) foreach (var n in p.needs) S.stats[n].requested++;
            S.guests.Clear();
            S.nextPlan = 0;
            S.arrivalsOpen = true;
            S.waveTime = 0;
            S.satisfaction = 100f;
            S.phase = GamePhase.WaveActive;
            WaveStarted?.Invoke();
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Advances the active wave by dt seconds: guests arrive, walk to the building of their need,
        /// queue, get served (first come, first served) and go on to their next need or leave.
        /// </summary>
        public void Tick(float dt)
        {
            if (!InWave || dt <= 0) return;
            dt = Math.Min(dt, 0.25f);
            S.waveTime += dt;

            // arrivals
            while (S.arrivalsOpen && S.nextPlan < S.plans.Count && S.plans[S.nextPlan].time <= S.waveTime)
            {
                var p = S.plans[S.nextPlan++];
                S.guests.Add(new Guest
                {
                    id = S.nextGuestId++, skin = p.skin, needs = new List<int>(p.needs),
                    stage = GuestStage.Walking, timer = Cfg.walkTime,
                });
            }
            float duration = Cfg.Wave(S.waveIndex).duration;
            if (S.arrivalsOpen && (S.nextPlan >= S.plans.Count || (duration > 0 && S.waveTime >= duration)))
                CloseArrivals();

            // guests
            foreach (var g in S.guests)
            {
                switch (g.stage)
                {
                    case GuestStage.Walking:
                        g.timer -= dt;
                        if (g.timer <= 0) { g.stage = GuestStage.Queued; g.waited = 0; }
                        break;
                    case GuestStage.Queued:
                        g.waited += dt;
                        if (g.waited > Cfg.patience) Fail(g);
                        break;
                    case GuestStage.InService:
                        // the workers of the building decide how fast the service goes
                        g.progress += dt / ServiceTime(g.CurrentNeed);
                        if (g.progress >= 1f) Serve(g);
                        break;
                    case GuestStage.Leaving:
                        g.timer -= dt;
                        if (g.timer <= 0) g.stage = GuestStage.Done;
                        break;
                }
            }
            S.guests.RemoveAll(g => g.stage == GuestStage.Done);

            // queues -> free service slots, first come first served
            foreach (var b in S.buildings) FillServiceSlots(b.need);
            S.satisfaction = LiveSatisfaction();

            // the wave ends only when no new guests come and every queue is empty
            if (S.phase == GamePhase.WaveFinishing && RemainingRequests() == 0) EndWave();
            Changed?.Invoke();
        }

        /// <summary>Guests waiting in the queue of an open building go into its free service slots (first come, first served).</summary>
        void FillServiceSlots(int need)
        {
            var b = B(need);
            if (!b.unlocked) return;
            int free = Slots(need) - InServiceCount(need);
            foreach (var g in S.guests)
            {
                if (free <= 0) break;
                if (g.stage != GuestStage.Queued || g.CurrentNeed != need) continue;
                g.stage = GuestStage.InService;
                g.progress = 0;
                free--;
            }
        }

        /// <summary>
        /// The building that just got a worker is updated in the same moment: it counts as staffed,
        /// and during a wave its waiting guests are taken into service right away, not on the next tick.
        /// </summary>
        void UpdateNewBuilding(int need)
        {
            if (InWave) FillServiceSlots(need);
            S.satisfaction = InWave ? LiveSatisfaction() : S.satisfaction;
            BuildingStaffed?.Invoke(need);
        }

        /// <summary>WAVE_FINISHING -> WAVE_COMPLETE: the final Wave Satisfaction is fixed.</summary>
        void EndWave()
        {
            S.guests.Clear();   // the last guests walk off the island
            S.satisfaction = WaveSatisfaction();
            S.phase = GamePhase.WaveComplete;
            LastResult = MakeResult();   // the results screen reads this snapshot
            _newNeeds.Clear();   // the first wave with the new needs is over
            LastResult.unlockedAreas = UnlockReachedAreas();   // SCRUM-128/132: a completed milestone opens its area at once
            WaveEnded?.Invoke();
        }

        /// <summary>
        /// Stops new requests: no more guests arrive in this wave. Guests that have not arrived yet
        /// are dropped together with their requests; guests already in the resort are still served.
        /// </summary>
        public void CloseArrivals()
        {
            if (!S.arrivalsOpen) return;
            for (int i = S.nextPlan; i < S.plans.Count; i++)
                foreach (var n in S.plans[i].needs) S.stats[n].requested--;
            if (S.nextPlan < S.plans.Count) S.plans.RemoveRange(S.nextPlan, S.plans.Count - S.nextPlan);
            S.arrivalsOpen = false;
            // the wave goes on until the guests already in the resort are served
            if (S.phase == GamePhase.WaveActive) S.phase = GamePhase.WaveFinishing;
            ArrivalsClosed?.Invoke();
            Changed?.Invoke();
        }

        void Serve(Guest g)
        {
            var st = S.stats[g.CurrentNeed];
            st.served++;
            st.score += RequestScore(g.waited);
            g.index++;
            g.progress = 0;
            g.waited = 0;
            g.timer = Cfg.walkTime;
            g.stage = g.index < g.needs.Count ? GuestStage.Walking : GuestStage.Leaving;
        }

        /// <summary>
        /// The guest waited longer than the patience: the request fails (score 0) and the guest
        /// gives up the remaining needs as well and leaves the resort.
        /// </summary>
        void Fail(Guest g)
        {
            S.stats[g.CurrentNeed].failed++;
            for (int k = g.index + 1; k < g.needs.Count; k++) S.stats[g.needs[k]].failed++;
            g.index = g.needs.Count;
            g.progress = 0;
            g.timer = Cfg.walkTime;
            g.stage = GuestStage.Leaving;
        }
    }
}
