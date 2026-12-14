using System;
using UnityEngine;

namespace IslandTycoon
{
    [Serializable]
    public class NeedConfig
    {
        public NeedType need;
        public string buildingName;
        [Tooltip("Sprite key: Buildings/<key>_lv1")]
        public string spriteKey;

        [Header("Guest need")]
        [Tooltip("Guests can ask for this need (its building must be open)")]
        public bool enabled;
        public string displayName;
        [Tooltip("Icon sprite key, shown in guest bubbles and panels")]
        public string icon;
        [Tooltip("Seconds to serve one guest")]
        public float baseServiceTime = 4f;
        [Tooltip("How often guests ask for this need compared to the others")]
        public float weight = 1f;
        [Tooltip("Coins earned for one served request")]
        public int coinsPerServe = 5;
        [Tooltip("Coins for the upgrade from level 1 to 2; later levels cost more (upgradeCostMultiplier)")]
        public int upgradeCostBase = 60;
    }

    [Serializable]
    public class PlotConfig
    {
        public NeedType need;
        [Tooltip("Centre of the sand plot in background pixels")]
        public Vector2 pixel;
        [Tooltip("Plot width in background pixels")]
        public float width = 250;
        [Tooltip("Completed waves before the area can be opened (0 = open from start)")]
        public int unlockAfterWave;
        [Tooltip("Locked area is overgrown jungle instead of a fence")]
        public bool jungleLock;
        [Tooltip("Coins to buy the area once its milestone is reached (0 = it opens by itself)")]
        public int price;
    }

    [Serializable]
    public class IslandConfig
    {
        /// <summary>Wave that opens the Pool area when completed (SCRUM-132).</summary>
        public const int PoolUnlockWave = 3;

        public string name = "Palm Island";
        [Tooltip("Sprite key under Resources/IslandTycoon/Sprites")]
        public string background = "Backgrounds/island_main";
        [Tooltip("Size of the background art in pixels (used when the sprite is missing)")]
        public Vector2 backgroundPixels = new Vector2(1672, 941);
        [Tooltip("Workers the resort starts with, spread over the open buildings")]
        public int startWorkers = 3;
        [Tooltip("Where free workers wait, in background pixels")]
        public Vector2 freeWorkersPixel = new Vector2(700, 655);
        public PlotConfig[] plots =
        {
            new PlotConfig { need = NeedType.Rooms,     pixel = new Vector2(460, 355),  width = 250 },
            new PlotConfig { need = NeedType.Drinks,    pixel = new Vector2(435, 570),  width = 270 },
            new PlotConfig { need = NeedType.Food,      pixel = new Vector2(1160, 615), width = 270 },
            // SCRUM-132: the Pool area opens after the player completes Wave 3
            new PlotConfig { need = NeedType.Relax,     pixel = new Vector2(1230, 395), width = 255, unlockAfterWave = PoolUnlockWave, price = 120 },
            new PlotConfig { need = NeedType.OceanView, pixel = new Vector2(835, 235),  width = 250, unlockAfterWave = 6, jungleLock = true },
        };
    }

    /// <summary>How many guests come in a wave and what they ask for.</summary>
    [Serializable]
    public class WaveConfig
    {
        public int guests = 5;
        [Tooltip("Seconds between guest arrivals")]
        public float spacing = 3f;
        [Tooltip("Arrivals stop after this many seconds (0 = when the last planned guest arrives)")]
        public float duration;
        [Tooltip("Needs per guest (each guest asks for different needs)")]
        public int minNeeds = 1;
        public int maxNeeds = 1;
        [Tooltip("Per-need weight multipliers: Rooms, Drinks, Food, Relax, OceanView")]
        public float[] weights = { 1, 1, 1, 1, 1 };
    }

    /// <summary>
    /// All tunable numbers live here, separate from game logic.
    /// Create an asset (Assets > Create > Island Tycoon > Game Config) in
    /// Resources/IslandTycoon to override the defaults.
    /// </summary>
    [CreateAssetMenu(menuName = "Island Tycoon/Game Config", fileName = "GameConfig")]
    public class GameConfig : ScriptableObject
    {
        [Header("Start")]
        public int startCoins = 60;
        public int startEnergy = 6;
        [Tooltip("Most Energy the player can hold")]
        public int maxEnergy = 30;

        [Header("Workers")]
        [Tooltip("Coins paid for moving one worker (0 = moves are free)")]
        public int workerMoveCost = 0;

        [Header("Building levels")]
        [Tooltip("Highest level a building can be upgraded to (level 1 = as built)")]
        [Range(1, 5)]
        public int maxBuildingLevel = 3;
        [Tooltip("Price multiplier per upgrade: [0] = level 1->2, [1] = level 2->3, ...")]
        public float[] upgradeCostMultiplier = { 1f, 2.5f };
        [Tooltip("Service speed of a building per level: [0] = level 1, [1] = level 2, ...")]
        public float[] levelSpeed = { 1f, 1.35f, 1.75f };
        [Tooltip("Guests served at the same time per level (multiplies serviceSlots)")]
        public int[] levelCapacity = { 1, 2, 3 };

        [Header("Building performance")]
        [Tooltip("Service speed of an open building with no worker (1 = normal speed). Guests are still served, just slowly.")]
        [Range(0.05f, 1f)]
        public float noWorkerFactor = 0.35f;
        [Tooltip("Extra speed of every worker after the first one (0.5 = +50 % per worker)")]
        [Range(0f, 2f)]
        public float extraWorkerBonus = 0.5f;

        [Header("Guests")]
        [Tooltip("Seconds a guest walks from the boat / between buildings")]
        public float walkTime = 2f;
        [Tooltip("Guests served at the same time by one building")]
        public int serviceSlots = 1;
        [Tooltip("Seconds a guest is willing to wait in a queue")]
        public float patience = 12f;

        [Header("Satisfaction")]
        [Tooltip("Served within this part of the patience = perfect score")]
        public float fastServeFraction = 0.35f;
        [Tooltip("Score of a request served right before the patience runs out")]
        public float lateScore = 0.4f;

        [Header("Wave rating")]
        [Tooltip("Wave Satisfaction (0..100) needed for 1, 2 and 3 stars")]
        public int star1 = 40;
        public int star2 = 70;
        public int star3 = 90;

        [Header("Wave rewards")]
        [Tooltip("Bonus coins per satisfaction point at the end of a wave")]
        public float satisfactionCoinBonus = 0.2f;
        [Tooltip("The bonus grows with every wave by this part")]
        public float bonusGrowthPerWave = 0.25f;
        [Tooltip("Energy earned per star")]
        public int energyPerStar = 1;
        [Tooltip("Resort Value per served request and per star")]
        public int valuePerServe = 2;
        public int valuePerStar = 10;

        [Tooltip("A service whose average request score reaches this (0..1) worked well in the wave")]
        [Range(0f, 1f)]
        public float goodServiceScore = 0.8f;

        [Header("Bottleneck")]
        [Tooltip("This many guests waiting at one building = bottleneck")]
        public int bottleneckQueue = 3;
        [Tooltip("A guest waited longer than this part of the patience = bottleneck")]
        public float bottleneckWaitFraction = 0.5f;

        [Header("Needs / buildings")]
        public NeedConfig[] needs =
        {
            new NeedConfig { need = NeedType.Rooms,     buildingName = "Guest Hotel", spriteKey = "rooms",
                             enabled = true, displayName = "Rooms", icon = "UI/Icons/icon_need_rooms", baseServiceTime = 8.0f, coinsPerServe = 6, upgradeCostBase = 70 },
            new NeedConfig { need = NeedType.Drinks,    buildingName = "Tiki Bar",    spriteKey = "bar",
                             enabled = true, displayName = "Drinks", icon = "UI/Icons/icon_need_drinks", baseServiceTime = 4.8f, coinsPerServe = 4, upgradeCostBase = 50 },
            new NeedConfig { need = NeedType.Food,      buildingName = "Restaurant",  spriteKey = "food",
                             enabled = true, displayName = "Food", icon = "UI/Icons/icon_need_food", baseServiceTime = 7.2f, coinsPerServe = 5, upgradeCostBase = 60 },
            new NeedConfig { need = NeedType.Relax,     buildingName = "Pool",        spriteKey = "pool",
                             enabled = true, displayName = "Relax", icon = "UI/Icons/icon_need_relax", baseServiceTime = 8.0f, coinsPerServe = 7, upgradeCostBase = 90 },
            new NeedConfig { need = NeedType.OceanView, buildingName = "Bungalows",   spriteKey = "bungalows",
                             enabled = true, displayName = "Ocean View", icon = "UI/Icons/icon_need_oceanview", baseServiceTime = 9.6f, coinsPerServe = 10, upgradeCostBase = 130 },
        };

        [Header("Island")]
        public IslandConfig island = new IslandConfig();

        [Header("Waves")]
        [Tooltip("Predefined waves of the game, Wave 1 to Wave 8. After the last one the last wave repeats.")]
        public WaveConfig[] waves =
        {
            // volume of needs: more guests, closer together, later with 2 needs each
            // composition (weights: Rooms, Drinks, Food, Relax, OceanView): every wave stresses another service;
            // Relax opens after wave 3 and Ocean View after wave 6, so their weights matter from wave 4 / wave 7
            new WaveConfig { guests = 5,  spacing = 3.0f,  minNeeds = 1, maxNeeds = 1, weights = new float[] { 1,    1,    1,    1,    1    } },   // Wave 1 – even mix
            new WaveConfig { guests = 7,  spacing = 2.7f,  minNeeds = 1, maxNeeds = 1, weights = new float[] { 1,    1.5f, 1,    1,    1    } },   // Wave 2 – thirsty guests
            new WaveConfig { guests = 8,  spacing = 2.55f, minNeeds = 1, maxNeeds = 2, weights = new float[] { 1,    1,    1.5f, 1,    1    } },   // Wave 3 – hungry guests
            new WaveConfig { guests = 9,  spacing = 2.4f,  minNeeds = 1, maxNeeds = 2, weights = new float[] { 1,    1,    1,    1.5f, 1    } },   // Wave 4 – the Pool opens
            new WaveConfig { guests = 10, spacing = 2.2f,  minNeeds = 1, maxNeeds = 2, weights = new float[] { 1.5f, 1,    1,    1,    1    } },   // Wave 5 – full Hotel
            new WaveConfig { guests = 12, spacing = 2.05f, minNeeds = 1, maxNeeds = 2, weights = new float[] { 1,    1.5f, 1.5f, 1,    1    } },   // Wave 6 – bar and food rush
            new WaveConfig { guests = 13, spacing = 1.85f, minNeeds = 1, maxNeeds = 2, weights = new float[] { 1,    1,    1,    1,    1.5f } },   // Wave 7 – Bungalows open
            new WaveConfig { guests = 15, spacing = 1.7f,  minNeeds = 2, maxNeeds = 2, weights = new float[] { 1,    1,    1,    1,    1    } },   // Wave 8 – everything at once
        };

        /// <summary>Number of predefined waves (8 by default).</summary>
        public int WaveCount => waves == null ? 0 : waves.Length;

        /// <summary>Expected number of requests (needs) in a 0-based wave: guests x average needs per guest (SCRUM-68).</summary>
        public float RequestVolume(int index)
        {
            var w = Wave(index);
            int min = Mathf.Max(1, w.minNeeds), max = Mathf.Max(min, w.maxNeeds);
            return Mathf.Max(1, w.guests) * (min + max) * 0.5f;
        }

        /// <summary>
        /// Share 0..1 of one need among the needs open in a wave (SCRUM-69): its weight in the wave
        /// times the need's own weight, against the sum over the open needs.
        /// </summary>
        public float NeedShare(int index, int need, bool[] open)
        {
            var w = Wave(index);
            float total = 0, mine = 0;
            for (int n = 0; n < needs.Length && n < open.Length; n++)
            {
                if (!open[n]) continue;
                float wn = (w.weights != null && n < w.weights.Length ? w.weights[n] : 1f) * Need(n).weight;
                total += Mathf.Max(0.01f, wn);
                if (n == need) mine = Mathf.Max(0.01f, wn);
            }
            return total <= 0 ? 0 : mine / total;
        }

        /// <summary>The 0-based wave is one of the predefined waves (not a repeat of the last one).</summary>
        public bool IsPredefinedWave(int index) => index >= 0 && index < WaveCount;

        public const string ResourcePath = "IslandTycoon/GameConfig";

        public static GameConfig Load()
        {
            var cfg = Resources.Load<GameConfig>(ResourcePath);
            return cfg != null ? cfg : CreateInstance<GameConfig>();
        }

        public NeedConfig Need(NeedType t) => Need((int)t);

        public NeedConfig Need(int t)
        {
            foreach (var n in needs) if ((int)n.need == t) return n;
            string name = ((NeedType)t).ToString();
            return new NeedConfig { need = (NeedType)t, buildingName = name, spriteKey = name.ToLower(), displayName = name };
        }

        /// <summary>Config of a 0-based wave; past the end of the list the last wave repeats.</summary>
        public WaveConfig Wave(int index)
        {
            if (waves == null || waves.Length == 0) return new WaveConfig();
            return waves[Mathf.Clamp(index, 0, waves.Length - 1)];
        }

        /// <summary>Final rating of a wave: 0..3 stars for its Wave Satisfaction.</summary>
        public int Stars(float satisfaction)
        {
            if (satisfaction >= star3) return 3;
            if (satisfaction >= star2) return 2;
            if (satisfaction >= star1) return 1;
            return 0;
        }

        public PlotConfig Plot(int need)
        {
            foreach (var p in island.plots) if ((int)p.need == need) return p;
            return null;
        }
    }
}
