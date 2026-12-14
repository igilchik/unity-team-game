using System;
using System.Text;
using UnityEngine;

namespace IslandTycoon
{
    /// <summary>
    /// Headless checks of the game rules and the UI bindings.
    /// Run from the menu Island Tycoon > Run Self Test (result goes to the Console).
    /// Works in Edit mode and in Play mode.
    /// </summary>
    public static class SelfTest
    {
        static StringBuilder _sb;
        static int _fails;

        public static bool Passed => _fails == 0;

        public static string Run()
        {
            _sb = new StringBuilder();
            _fails = 0;
            var cfg = GameConfig.Load();

            Section("SCRUM-22 Home view data", () => HomeData(cfg));
            Section("SCRUM-23 AWAITING_WAVE", () => AwaitingWave(cfg));
            Section("SCRUM-27 Start wave", () => StartWave(cfg));
            Section("SCRUM-40 Guest needs generation", () => NeedsGeneration(cfg));
            Section("SCRUM-47 Wave Needs Panel during a wave", () => NeedsPanelDuringWave(cfg));
            Section("SCRUM-79 Moving workers between buildings", () => WorkerMoves(cfg));
            Section("SCRUM-53 Satisfaction and bottlenecks", () => SatisfactionBottleneck(cfg));
            Section("SCRUM-59 Wave end with a backlog", () => WaveEndBacklog());
            Section("SCRUM-86 Moving workers costs no currency", () => FreeMoves(cfg));
            Section("SCRUM-92 Building performance with and without a worker", () => WorkerPerformance());
            Section("SCRUM-100 Wave Complete screen shows the finished wave", () => WaveCompleteScreen());
            Section("SCRUM-108 Resource update and Claim Rewards", () => ResourceUpdate());
            Section("SCRUM-71 All 8 waves", () => AllWaves());
            Section("SCRUM-116 Upgrade with enough and not enough coins", () => UpgradeCoins());
            Section("SCRUM-32 Forecast for every wave", () => ForecastWaves());
            Section("SCRUM-123 Upgrade Now on the suggestion screen", () => SuggestionUpgradeNow());
            Section("SCRUM-124 Later and back to the main view", () => SuggestionLater());
            Section("SCRUM-178 Energy reward under the limit", () => EnergyRewardCap());
            Section("SCRUM-130 Area before and after the milestone", () => AreaMilestone());
            Section("SCRUM-137 Pool unlock after Wave 3", () => PoolUnlock());

            _sb.Insert(0, _fails == 0 ? "ALL CHECKS PASSED\n" : $"{_fails} CHECK(S) FAILED\n");
            return _sb.ToString();
        }

        static void Check(bool ok, string what)
        {
            if (!ok) _fails++;
            _sb.AppendLine((ok ? "PASS " : "FAIL ") + what);
        }

        static void Section(string name, Action body)
        {
            _sb.AppendLine("== " + name);
            try { body(); }
            catch (Exception e) { Check(false, $"{name} threw {e.GetType().Name}: {e.Message}"); }
        }

        static void Dispose(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o);
            else UnityEngine.Object.DestroyImmediate(o);
        }

        // ------------------------------------------------------------------ SCRUM-22

        /// <summary>The Home view shows the right values and follows changes of the data.</summary>
        static void HomeData(GameConfig cfg)
        {
            var m = new GameModel(cfg);
            Check(m.S.coins == cfg.startCoins, "start Coins come from the config");
            Check(m.S.energy == cfg.startEnergy, "start Energy comes from the config");
            Check(m.S.resortValue == 0, "Resort Value starts at 0");
            Check(m.B(NeedType.Rooms).unlocked && m.B(NeedType.Drinks).unlocked && m.B(NeedType.Food).unlocked,
                "Hotel, Bar and Restaurant are open at start");
            Check(!m.B(NeedType.Relax).unlocked && !m.B(NeedType.OceanView).unlocked, "Pool and Bungalows are locked at start");
            Check(m.OpenBuildings == 3, "3 buildings open");

            var go = new GameObject("SelfTest_Hud");
            try
            {
                var hud = go.AddComponent<HudView>();
                hud.Build(m);
                Check(hud.CoinsText.text == cfg.startCoins.ToString(), "HUD shows start Coins");
                Check(hud.EnergyText.text == cfg.startEnergy.ToString(), "HUD shows start Energy");
                Check(hud.ValueText.text == "0", "HUD shows Resort Value 0");
                Check(hud.StatusText.text.Contains(cfg.island.name), "HUD shows the island name");
                Check(hud.StatusText.text.Contains("3 of 5"), "HUD shows open buildings");

                m.S.coins += 25;
                m.S.energy -= 1;
                m.S.resortValue = 40;
                m.NotifyChanged();
                Check(hud.CoinsText.text == (cfg.startCoins + 25).ToString(), "HUD follows Coins changes");
                Check(hud.EnergyText.text == (cfg.startEnergy - 1).ToString(), "HUD follows Energy changes");
                Check(hud.ValueText.text == "40", "HUD follows Resort Value changes");
            }
            finally { Dispose(go); }
        }

        // ------------------------------------------------------------------ SCRUM-23

        static void AwaitingWave(GameConfig cfg)
        {
            var m = new GameModel(cfg);
            Check(m.Phase == GamePhase.AwaitingWave && m.AwaitingWave, "new game starts in AWAITING_WAVE");
            Check(m.WaveNumber == 1, "first wave is wave 1");
            Check(m.CanStartWave, "Start Wave allowed in AWAITING_WAVE");
        }

        // ------------------------------------------------------------------ SCRUM-27

        static void StartWave(GameConfig cfg)
        {
            var m = new GameModel(cfg);
            int started = 0;
            m.WaveStarted += () => started++;
            Check(m.StartWave(), "StartWave from AWAITING_WAVE");
            Check(m.Phase == GamePhase.WaveActive, "AWAITING_WAVE -> WAVE_ACTIVE");
            Check(started == 1, "WaveStarted raised once");
            Check(!m.CanStartWave && !m.StartWave(), "StartWave refused during WAVE_ACTIVE");
            Check(started == 1 && m.Phase == GamePhase.WaveActive, "second start changes nothing");
            m.Tick(0.1f);
            m.Tick(0.1f);
            Check(Mathf.Abs(m.S.waveTime - 0.2f) < 0.001f, "wave time runs during the wave");
            var idle = new GameModel(cfg);
            idle.Tick(1f);
            Check(idle.S.waveTime == 0 && idle.Phase == GamePhase.AwaitingWave, "nothing runs before the wave");

            // the button follows the state
            var m2 = new GameModel(cfg);
            int pressed = 0;
            var go = new GameObject("SelfTest_StartWave");
            try
            {
                var hud = go.AddComponent<HudView>();
                hud.Build(m2, () => { pressed++; m2.StartWave(); });
                Check(hud.StartWaveButton.gameObject.activeSelf, "START WAVE visible in AWAITING_WAVE");
                hud.StartWaveButton.onClick.Invoke();
                Check(pressed == 1 && m2.Phase == GamePhase.WaveActive, "START WAVE starts the wave");
                Check(!hud.StartWaveButton.gameObject.activeSelf, "START WAVE hidden during the wave");
                Check(hud.StatusText.text.Contains("in progress"), "HUD shows the running wave");
            }
            finally { Dispose(go); }
        }
    

        // ------------------------------------------------------------------ SCRUM-40

        static void NeedsGeneration(GameConfig cfg)
        {
            var m = new GameModel(cfg);
            var wc = cfg.Wave(0);
            var plans = m.GeneratePlans(0);
            Check(plans.Count == wc.guests, $"wave 1 brings {wc.guests} guests");

            bool countsOk = true, unique = true, onlyActive = true, ordered = true;
            int total = 0;
            for (int i = 0; i < plans.Count; i++)
            {
                var p = plans[i];
                countsOk &= p.needs.Count >= Mathf.Max(1, wc.minNeeds) && p.needs.Count <= wc.maxNeeds;
                for (int a = 0; a < p.needs.Count; a++)
                {
                    onlyActive &= m.IsNeedActive(p.needs[a]);
                    for (int b = a + 1; b < p.needs.Count; b++) unique &= p.needs[a] != p.needs[b];
                }
                if (i > 0) ordered &= p.time > plans[i - 1].time;
                total += p.needs.Count;
            }
            Check(countsOk, "needs per guest within the wave config");
            Check(unique, "a guest never asks twice for the same need");
            Check(onlyActive, "only needs of open buildings are generated (no Relax / Ocean View yet)");
            Check(ordered, "guests arrive one after another");

            var again = new GameModel(cfg).GeneratePlans(0);
            bool same = again.Count == plans.Count;
            for (int i = 0; same && i < plans.Count; i++)
                same = again[i].needs.Count == plans[i].needs.Count && again[i].needs[0] == plans[i].needs[0];
            Check(same, "the same wave always brings the same guests");

            m.StartWave();
            int requested = 0;
            foreach (var st in m.S.stats) requested += st.requested;
            Check(m.S.plans.Count == plans.Count && requested == total, "StartWave counts every request");

            // weights and the prepared needs follow the config
            var custom = UnityEngine.ScriptableObject.CreateInstance<GameConfig>();
            try
            {
                custom.waves = new[] { new WaveConfig { guests = 20, minNeeds = 2, maxNeeds = 2, weights = new float[] { 0, 0, 0, 1, 0 } } };
                var mc = new GameModel(custom);
                Check(Has(mc.GeneratePlans(0), NeedType.Relax) == false, "Relax is not asked for while the Pool is locked");
                mc.B(NeedType.Relax).unlocked = true;
                var withPool = mc.GeneratePlans(0);
                Check(Has(withPool, NeedType.Relax), "Relax is asked for once the Pool is open");
                Check(withPool[0].needs.Count == 2, "2 needs per guest when the wave says so");

                custom.Need(NeedType.Drinks).enabled = false;
                Check(!Has(mc.GeneratePlans(0), NeedType.Drinks), "a disabled need is never generated");
            }
            finally { Dispose(custom); }
        }

        static bool Has(System.Collections.Generic.List<GuestPlan> plans, NeedType need)
        {
            foreach (var p in plans) if (p.needs.Contains((int)need)) return true;
            return false;
        }
    

        // ------------------------------------------------------------------ SCRUM-47

        static NeedsPanel MakePanel(GameModel m, GameObject go)
        {
            var canvas = UIFactory.Canvas("SelfTestCanvas");
            canvas.transform.SetParent(go.transform, false);
            var panel = go.AddComponent<NeedsPanel>();
            panel.Build(m, canvas.transform);
            return panel;
        }

        static void NeedsPanelDuringWave(GameConfig cfg)
        {
            var m = new GameModel(cfg);
            var go = new GameObject("SelfTest_Needs");
            try
            {
                var panel = MakePanel(m, go);
                int rooms = (int)NeedType.Rooms;
                Check(panel.Header.text == "GUEST NEEDS", "panel header before the wave");
                Check(panel.RowVisible(rooms) && panel.RowVisible((int)NeedType.Drinks) && panel.RowVisible((int)NeedType.Food),
                    "rows for Rooms, Drinks and Food");
                Check(!panel.RowVisible((int)NeedType.Relax) && !panel.RowVisible((int)NeedType.OceanView), "no rows for locked needs");
                Check(panel.RowValue(rooms).Contains("no guests"), "no values before the wave");

                m.StartWave();
                Check(panel.Header.text == "WAVE 1 NEEDS", "panel header during the wave");
                int busiest = rooms;
                for (int n = 0; n < Needs.Count; n++) if (m.Stats(n).requested > m.Stats(busiest).requested) busiest = n;
                var st = m.Stats(busiest);
                Check(panel.RowValue(busiest).Contains($"0/{st.requested}"), "requests shown when the wave starts");

                int guard = 0;
                while (st.served == 0 && guard++ < 10000) m.Tick(0.1f);
                Check(st.served > 0 && panel.RowValue(busiest).Contains($"{st.served}/{st.requested}"), "served count follows the wave");

                guard = 0;
                bool queueShown = true;
                while (!m.AllGuestsDone && guard++ < 100000)
                {
                    m.Tick(0.1f);
                    for (int n = 0; n < Needs.Count; n++)
                        if (m.IsNeedActive(n)) queueShown &= panel.RowValue(n).Contains($"{m.QueueCount(n)} wait");
                }
                Check(m.AllGuestsDone, "every guest of the wave is resolved");
                Check(queueShown, "waiting guests are always shown");
                bool allResolved = true;
                for (int n = 0; n < Needs.Count; n++)
                    if (m.IsNeedActive(n)) allResolved &= m.Stats(n).Resolved == m.Stats(n).requested
                                                       && panel.RowValue(n).Contains($"{m.Stats(n).served}/{m.Stats(n).requested}");
                Check(allResolved, "panel ends with every request served or lost");
            }
            finally { Dispose(go); }

            // bottleneck: many guests for one building at once
            var rush = UnityEngine.ScriptableObject.CreateInstance<GameConfig>();
            var go2 = new GameObject("SelfTest_Bottleneck");
            try
            {
                rush.waves = new[] { new WaveConfig { guests = 8, spacing = 0.1f, weights = new float[] { 1, 0, 0, 0, 0 } } };
                var mb = new GameModel(rush);
                var panel = MakePanel(mb, go2);
                int rooms = (int)NeedType.Rooms;
                Check(!mb.IsBottleneck(rooms), "no bottleneck before the wave");
                mb.StartWave();
                for (int i = 0; i < 30; i++) mb.Tick(0.1f);
                Check(mb.QueueCount(rooms) >= rush.bottleneckQueue, "queue builds up at the Hotel");
                Check(mb.IsBottleneck(rooms), "long queue = bottleneck");
                Check(panel.RowWarning(rooms), "panel marks the bottleneck");
                Check(!mb.IsBottleneck((int)NeedType.Drinks) && !panel.RowWarning((int)NeedType.Drinks), "other needs are fine");
            }
            finally { Dispose(go2); Dispose(rush); }
        }
    

        // ------------------------------------------------------------------ SCRUM-79

        static void WorkerMoves(GameConfig cfg)
        {
            int rooms = (int)NeedType.Rooms, drinks = (int)NeedType.Drinks, food = (int)NeedType.Food, relax = (int)NeedType.Relax;
            var m = new GameModel(cfg);
            Check(m.S.totalWorkers == cfg.island.startWorkers, "resort starts with the configured workers");
            Check(m.Workers(rooms) == 1 && m.Workers(drinks) == 1 && m.Workers(food) == 1 && m.FreeWorkers == 0,
                "one worker in every open building");
            Check(m.Workers(relax) == 0, "no workers in a locked building");

            int moves = 0;
            m.WorkersMoved += n => moves++;
            int coins = m.S.coins;
            Check(!m.AssignWorker(drinks), "no free worker = cannot assign");
            Check(m.UnassignWorker(rooms) && m.FreeWorkers == 1 && m.Workers(rooms) == 0, "worker leaves the Hotel and is free");
            Check(m.AssignWorker(drinks) && m.Workers(drinks) == 2 && m.FreeWorkers == 0, "free worker goes to the Bar");
            Check(!m.UnassignWorker(rooms), "cannot take a worker from an empty building");
            Check(m.UnassignWorker(food) && !m.AssignWorker(relax) && m.FreeWorkers == 1, "locked Pool takes no workers");
            m.AssignWorker(food);
            Check(m.AssignedWorkers + m.FreeWorkers == m.S.totalWorkers, "no worker is lost or created");
            Check(moves == 4 && m.S.coins == coins, "every move is reported and costs nothing");

            // during the wave
            m.StartWave();
            Check(m.CanMoveWorkers, "workers can be moved during the wave");
            Check(m.PullWorker(rooms) && m.Workers(rooms) == 1 && m.Workers(drinks) == 1,
                "+ without free workers takes one from the busiest building");
            Check(m.UnassignWorker(food) && m.AssignWorker(drinks) && m.Workers(drinks) == 2, "moves are instant during the wave");
            Check(m.AssignedWorkers + m.FreeWorkers == m.S.totalWorkers, "still no worker lost");

            // the UI follows the moves
            var m2 = new GameModel(cfg);
            int selected = drinks;
            var go = new GameObject("SelfTest_Workers");
            try
            {
                var hud = go.AddComponent<HudView>();
                hud.Build(m2);
                var panel = go.AddComponent<WorkerPanel>();
                panel.Build(m2, hud.Root, () => selected, d => { if (d > 0) m2.PullWorker(selected); else m2.MoveWorker(selected, -1); }, () => selected = -1);
                panel.Refresh();
                Check(panel.Panel.gameObject.activeSelf && panel.WorkersText.text.EndsWith("1"), "panel shows the Bar with 1 worker");
                Check(hud.FreeWorkersText.text.EndsWith("0"), "HUD shows 0 free workers");
                panel.Minus.onClick.Invoke();
                Check(panel.WorkersText.text.EndsWith("0") && panel.FreeText.text.Contains("1"), "- updates the panel");
                Check(hud.FreeWorkersText.text.EndsWith("1"), "- updates the free workers in the HUD");
                panel.Plus.onClick.Invoke();
                Check(panel.WorkersText.text.EndsWith("1") && hud.FreeWorkersText.text.EndsWith("0"), "+ updates panel and HUD");

                selected = relax;
                panel.Refresh();
                Check(!panel.Minus.gameObject.activeSelf && !panel.Plus.gameObject.activeSelf && panel.InfoText.text.Contains("wave"),
                    "locked building shows when it opens, no - / +");
                selected = -1;
                panel.Refresh();
                Check(!panel.Panel.gameObject.activeSelf, "panel closes when nothing is selected");
            }
            finally { Dispose(go); }
        }
    

        // ------------------------------------------------------------------ SCRUM-53

        static void SatisfactionBottleneck(GameConfig cfg)
        {
            var m0 = new GameModel(cfg);
            Check(Mathf.Approximately(m0.RequestScore(0), 1f), "fast service = full score");
            Check(Mathf.Abs(m0.RequestScore(cfg.patience) - cfg.lateScore) < 0.001f, "late service = lateScore");
            Check(m0.RequestScore(cfg.patience * 0.8f) < 1f && m0.RequestScore(cfg.patience * 0.8f) > cfg.lateScore,
                "score falls the longer a guest waits");

            // calm wave: one guest at a time, nobody waits
            var calm = UnityEngine.ScriptableObject.CreateInstance<GameConfig>();
            var rush = UnityEngine.ScriptableObject.CreateInstance<GameConfig>();
            var go = new GameObject("SelfTest_Satisfaction");
            try
            {
                calm.waves = new[] { new WaveConfig { guests = 3, spacing = 20f, weights = new float[] { 1, 0, 0, 0, 0 } } };
                var mc = new GameModel(calm);
                mc.StartWave();
                for (int i = 0; i < 900; i++) mc.Tick(0.1f);
                Check(!mc.IsBottleneck((int)NeedType.Rooms), "no bottleneck in a calm wave");
                Check(mc.S.satisfaction >= 99.9f && mc.WaveSatisfaction() >= 99.9f, "no waiting = 100 % satisfaction");

                // rush wave: 8 guests at the Hotel at once
                rush.waves = new[] { new WaveConfig { guests = 8, spacing = 0.1f, weights = new float[] { 1, 0, 0, 0, 0 } } };
                var mr = new GameModel(rush);
                var hud = go.AddComponent<HudView>();
                hud.Build(mr);
                mr.StartWave();
                Check(hud.SatisfactionBar.gameObject.activeSelf && hud.SatisfactionText.text.Contains("100%"), "bar shows 100 % at the start");
                for (int i = 0; i < 30; i++) mr.Tick(0.1f);
                Check(mr.IsBottleneck((int)NeedType.Rooms), "rush creates a bottleneck");
                float atBottleneck = mr.S.satisfaction;
                for (int i = 0; i < 60; i++) mr.Tick(0.1f);
                Check(mr.S.satisfaction < atBottleneck && mr.S.satisfaction < 100f, "satisfaction falls while the queue waits");
                for (int i = 0; i < 1200; i++) mr.Tick(0.1f);
                Check(mr.Stats((int)NeedType.Rooms).failed > 0, "guests that wait too long are lost");
                Check(mr.WaveSatisfaction() < 50f, "a long bottleneck ruins the satisfaction");
                Check(hud.SatisfactionText.text.Contains($"{Mathf.RoundToInt(mr.S.satisfaction)}%"), "bar follows the satisfaction");
                Check(hud.SatisfactionFace.sprite == Art.Get(Art.FaceIcon(mr.S.satisfaction)), "smiley follows the satisfaction");
            }
            finally { Dispose(go); Dispose(calm); Dispose(rush); }
        }
    

        // ------------------------------------------------------------------ SCRUM-59

        static void WaveEndBacklog()
        {
            var rush = UnityEngine.ScriptableObject.CreateInstance<GameConfig>();
            var timed = UnityEngine.ScriptableObject.CreateInstance<GameConfig>();
            var go = new GameObject("SelfTest_WaveEnd");
            try
            {
                // 8 guests reach the Hotel at once: a long backlog after the last arrival
                rush.waves = new[] { new WaveConfig { guests = 8, spacing = 0.1f, weights = new float[] { 1, 0, 0, 0, 0 } } };
                var m = new GameModel(rush);
                var hud = go.AddComponent<HudView>();
                hud.Build(m);
                int closed = 0, ended = 0;
                m.ArrivalsClosed += () => closed++;
                m.WaveEnded += () => ended++;
                m.StartWave();
                Check(m.ArrivalsOpen && m.Phase == GamePhase.WaveActive, "arrivals open at the start");
                for (int i = 0; i < 30; i++) m.Tick(0.1f);
                Check(!m.ArrivalsOpen && closed == 1 && m.GuestsToCome == 0, "arrivals close after the last guest");
                Check(m.Phase == GamePhase.WaveFinishing, "WAVE_ACTIVE -> WAVE_FINISHING");
                Check(m.QueuedRequests() > 0 && m.RemainingRequests() > 0, "requests are still waiting in the queue");
                Check(!m.StartWave(), "no new wave while the last guests are served");
                Check(hud.StatusText.text.Contains("finishing") && hud.StatusText.text.Contains($"{m.RemainingRequests()} requests left"),
                    "HUD shows the remaining requests");

                bool neverEarly = true;
                int guard = 0;
                while (!m.WaveComplete && guard++ < 5000)
                {
                    neverEarly &= m.RemainingRequests() > 0 || m.QueuedRequests() == 0;
                    m.Tick(0.1f);
                    if (m.WaveComplete) break;
                    neverEarly &= m.RemainingRequests() > 0;   // still running = something is left
                }
                Check(neverEarly, "the wave never ends while requests are left");
                Check(m.WaveComplete && ended == 1, "the wave ends once the queues are empty");
                // SCRUM-176: count over every need: a guest of the rush may (rarely) ask for something else than the Hotel
                int requestedAll = 0, resolvedAll = 0;
                bool eachResolved = true;
                foreach (var s in m.S.stats)
                {
                    requestedAll += s.requested;
                    resolvedAll += s.Resolved;
                    eachResolved &= s.Resolved == s.requested && s.Remaining == 0;
                }
                Check(requestedAll == m.S.plans.Count && requestedAll == 8, $"8 requests of 8 guests counted ({requestedAll})");
                Check(eachResolved && resolvedAll == requestedAll, "every request served or lost, nothing left");
                Check(Mathf.Abs(m.S.satisfaction - m.WaveSatisfaction()) < 0.001f, "final satisfaction is fixed at the end");
                float t = m.S.waveTime;
                m.Tick(1f);
                Check(m.S.waveTime == t && ended == 1, "nothing runs after the wave ended");
                Check(hud.StatusText.text.Contains("complete"), "HUD shows the completed wave");

                // arrivals can also stop after a time limit: guests that did not come are dropped
                timed.waves = new[] { new WaveConfig { guests = 10, spacing = 1f, duration = 4.5f } };
                var mt = new GameModel(timed);
                mt.StartWave();
                for (int i = 0; i < 50; i++) mt.Tick(0.1f);
                int requested = 0;
                foreach (var s in mt.S.stats) requested += s.requested;
                Check(!mt.ArrivalsOpen && mt.S.plans.Count == 5, "arrivals stop after the wave duration (5 of 10 guests came)");
                Check(requested == 5, "requests of guests that did not come are dropped");
            }
            finally { Dispose(go); Dispose(rush); Dispose(timed); }
        }

        // ------------------------------------------------------------------ SCRUM-86

        /// <summary>Every kind of worker move (assign, take out, MOVE, + from another building) keeps coins and energy.</summary>
        static void FreeMoves(GameConfig cfg)
        {
            int rooms = (int)NeedType.Rooms, drinks = (int)NeedType.Drinks, food = (int)NeedType.Food;
            var m = new GameModel(cfg);
            Check(cfg.workerMoveCost == 0 && m.MoveCost == 0, "a move costs 0 coins");
            int coins = m.S.coins, energy = m.S.energy;

            Check(m.UnassignWorker(rooms) && m.AssignWorker(drinks), "take out + assign before the wave");
            Check(m.TransferWorker(drinks, rooms), "instant MOVE before the wave");
            Check(m.S.coins == coins && m.S.energy == energy, "no coins or energy spent before the wave");

            m.StartWave();
            for (int i = 0; i < 20; i++) m.Tick(0.1f);
            Check(m.TransferWorker(food, drinks) && m.PullWorker(food), "MOVE and + during the wave");
            Check(m.S.coins == coins && m.S.energy == energy, "no coins or energy spent during the wave");

            // the player can move workers even with an empty wallet
            m.S.coins = 0;
            m.S.energy = 0;
            Check(m.CanAffordMove && m.TransferWorker(rooms, food), "moves work with 0 coins");
            Check(m.S.coins == 0 && m.S.energy == 0, "the wallet stays at 0");
            Check(m.AssignedWorkers + m.FreeWorkers == m.S.totalWorkers, "no worker lost by the free moves");

            // the UI says so too
            var go = new GameObject("SelfTest_FreeMoves");
            try
            {
                var panel = go.AddComponent<WorkerPanel>();
                var hud = go.AddComponent<HudView>();
                hud.Build(m);
                panel.Build(m, hud.Root, () => drinks, d => { }, () => { }, () => { }, () => false);
                panel.Refresh();
                Check(panel.FreeText.text.Contains("moves are free"), "worker panel says moves are free");
                Check(panel.MoveTo.interactable, "MOVE is enabled with 0 coins");
            }
            finally { Dispose(go); }
        }

        // ------------------------------------------------------------------ SCRUM-92

        /// <summary>Seconds of wave time until the only Hotel guest of the wave is served.</summary>
        static float TimeToServe(GameModel m, int need, Action<GameModel> atHalf = null)
        {
            m.StartWave();
            bool half = false;
            for (int i = 0; i < 5000 && m.Stats(need).served == 0; i++)
            {
                m.Tick(0.05f);
                if (!half && atHalf != null)
                    foreach (var g in m.S.guests)
                        if (g.stage == GuestStage.InService && g.progress >= 0.5f) { half = true; atHalf(m); break; }
            }
            return m.Stats(need).served == 1 ? m.S.waveTime : float.PositiveInfinity;
        }

        static void WorkerPerformance()
        {
            int rooms = (int)NeedType.Rooms, drinks = (int)NeedType.Drinks;
            var cfg = UnityEngine.ScriptableObject.CreateInstance<GameConfig>();
            try
            {
                cfg.patience = 1000f;   // nobody leaves: we only measure the speed
                cfg.waves = new[] { new WaveConfig { guests = 1, spacing = 1f, weights = new float[] { 1, 0, 0, 0, 0 } } };

                var m0 = new GameModel(cfg);
                Check(Mathf.Approximately(m0.WorkerSpeed(0), cfg.noWorkerFactor), "no worker = noWorkerFactor speed");
                Check(Mathf.Approximately(m0.WorkerSpeed(1), 1f), "1 worker = normal speed");
                Check(Mathf.Approximately(m0.WorkerSpeed(2), 1f + cfg.extraWorkerBonus), "2 workers = faster");
                Check(m0.WorkerSpeed(0) < m0.WorkerSpeed(1) && m0.WorkerSpeed(1) < m0.WorkerSpeed(3), "more workers, more speed");
                Check(Mathf.Approximately(m0.ServiceTime(rooms), cfg.Need(rooms).baseServiceTime), "1 worker serves in baseServiceTime");
                Check(m0.Speed((int)NeedType.Relax) == 0f, "a locked building does not serve");

                // the same guest, three staffing variants
                var one = new GameModel(cfg);
                float tOne = TimeToServe(one, rooms);

                var none = new GameModel(cfg);
                none.UnassignWorker(rooms);
                Check(none.IsUnstaffed(rooms) && none.ServiceTime(rooms) > one.ServiceTime(rooms), "Hotel without a worker is slower");
                float tNone = TimeToServe(none, rooms);

                var two = new GameModel(cfg);
                two.UnassignWorker(drinks);
                two.AssignWorker(rooms);
                float tTwo = TimeToServe(two, rooms);

                Check(!float.IsInfinity(tNone), "a building without a worker still serves (slowly)");
                Check(tNone > tOne && tOne > tTwo, $"service time: no worker {tNone:0.0} s > 1 worker {tOne:0.0} s > 2 workers {tTwo:0.0} s");
                float walk = cfg.walkTime;
                float ratio = (tNone - walk) / Mathf.Max(0.01f, tOne - walk);
                Check(Mathf.Abs(ratio - 1f / cfg.noWorkerFactor) < 0.3f, $"no worker is {ratio:0.0}x slower (expected {1f / cfg.noWorkerFactor:0.0}x)");

                // the worker leaves in the middle of the service: the guest keeps his progress, the rest is slow
                var moved = new GameModel(cfg);
                float progressAtMove = -1;
                float tMoved = TimeToServe(moved, rooms, mm =>
                {
                    foreach (var g in mm.S.guests) if (g.stage == GuestStage.InService) progressAtMove = g.progress;
                    mm.TransferWorker(rooms, drinks);
                    foreach (var g in mm.S.guests) if (g.stage == GuestStage.InService) Check(Mathf.Approximately(g.progress, progressAtMove), "guest keeps the service progress after the move");
                });
                Check(progressAtMove >= 0.5f && tMoved > tOne && tMoved < tNone, "worker moved away mid-service: slower than 1 worker, faster than none");
            }
            finally { Dispose(cfg); }
        }

        // ------------------------------------------------------------------ SCRUM-100

        static void WaveCompleteScreen()
        {
            var cfg = UnityEngine.ScriptableObject.CreateInstance<GameConfig>();
            var go = new GameObject("SelfTest_WaveComplete");
            try
            {
                // a rush at the Hotel: some guests are lost, so the Hotel needs improvement
                cfg.waves = new[] { new WaveConfig { guests = 8, spacing = 0.1f, weights = new float[] { 1, 0, 0, 0, 0 } } };
                var m = new GameModel(cfg);
                var hud = go.AddComponent<HudView>();
                hud.Build(m);
                var screen = go.AddComponent<WaveCompleteView>();
                screen.Build(m, hud.Root);
                Check(!screen.IsOpen && m.LastResult == null, "screen is closed before any wave ended");

                m.StartWave();
                for (int i = 0; i < 50; i++) m.Tick(0.1f);
                Check(!screen.IsOpen, "screen stays closed during the wave");
                for (int i = 0; i < 5000 && !m.WaveComplete; i++) m.Tick(0.1f);

                var r = m.LastResult;
                Check(m.WaveComplete && r != null && r.wave == 1, "the finished wave leaves a result");
                Check(screen.IsOpen && screen.Result == r, "screen opens by itself with that result");
                Check(screen.TitleText.text == "WAVE 1 COMPLETE", "title names the wave");
                Check(r.stars == cfg.Stars(r.satisfaction) && screen.StarsShown == r.stars, $"{r.stars} star(s) for {r.satisfaction:0} % satisfaction");
                Check(screen.SatisfactionText.text.Contains($"{Mathf.RoundToInt(r.satisfaction)}%"), "screen shows the reached satisfaction");
                Check(screen.SatisfactionFace.sprite == Art.Get(Art.FaceIcon(r.satisfaction)), "smiley matches the satisfaction");

                var w = m.WaveRewards();
                Check(r.reward.coins == w.coins && r.reward.coins > 0, "coins reward is shown");
                Check(screen.CoinsReward.text == "+" + r.reward.coins && screen.EnergyReward.text == "+" + r.reward.energy
                      && screen.ValueReward.text == "+" + r.reward.resortValue, "rewards on the screen match the result");
                Check(m.S.coins == cfg.startCoins, "rewards are only shown, not added yet");

                int rooms = (int)NeedType.Rooms;
                Check(screen.RowVisible(rooms) && !screen.RowVisible((int)NeedType.Drinks), "only requested services have a row");
                Check(screen.RowCount(rooms) == $"{r.stats[rooms].served}/{r.stats[rooms].requested}", "row shows served / requested");
                Check(r.stats[rooms].failed > 0 && screen.RowState(rooms).StartsWith("needs improvement") && screen.RowState(rooms).Contains("lost"),
                    "Hotel with lost guests needs improvement");

                // the snapshot does not change any more
                m.S.stats[rooms].served += 100;
                m.Tick(0.1f);
                Check(r.stats[rooms].served != m.S.stats[rooms].served && screen.RowCount(rooms) == $"{r.stats[rooms].served}/{r.stats[rooms].requested}",
                    "screen keeps the finished wave's numbers");

                screen.ContinueButton.onClick.Invoke();
                Check(!screen.IsOpen, "CONTINUE closes the screen");
                m.NotifyChanged();
                Check(!screen.IsOpen, "the closed screen does not open again for the same wave");

                // a calm wave: every service worked well
                var calm = UnityEngine.ScriptableObject.CreateInstance<GameConfig>();
                try
                {
                    calm.waves = new[] { new WaveConfig { guests = 3, spacing = 20f, weights = new float[] { 1, 0, 0, 0, 0 } } };
                    var mc = new GameModel(calm);
                    mc.StartWave();
                    for (int i = 0; i < 5000 && !mc.WaveComplete; i++) mc.Tick(0.1f);
                    var screen2 = go.AddComponent<WaveCompleteView>();
                    screen2.Build(mc, hud.Root);
                    Check(screen2.IsOpen && screen2.StarsShown == 3, "calm wave: 3 stars (screen built after the wave also opens)");
                    Check(screen2.RowState(rooms) == "worked well", "calm wave: Hotel worked well");
                }
                finally { Dispose(calm); }
            }
            finally { Dispose(go); Dispose(cfg); }
        }

        // ------------------------------------------------------------------ SCRUM-108

        static void ResourceUpdate()
        {
            var cfg = UnityEngine.ScriptableObject.CreateInstance<GameConfig>();
            var go = new GameObject("SelfTest_Resources");
            try
            {
                var m = new GameModel(cfg);
                int coinsEv = 0, energyEv = 0, valueEv = 0, claimEv = 0;
                m.CoinsAdded += a => coinsEv++;
                m.EnergyAdded += a => energyEv++;
                m.ResortValueChanged += d => valueEv++;
                m.RewardsClaimed += r => claimEv++;

                // single resources
                int c0 = m.S.coins;
                Check(m.AddCoins(15) == 15 && m.S.coins == c0 + 15 && coinsEv == 1, "AddCoins adds coins");
                Check(m.AddCoins(0) == 0 && m.AddCoins(-7) == 0 && m.S.coins == c0 + 15 && coinsEv == 1, "0 or negative coins change nothing");

                int e0 = m.S.energy;
                Check(m.AddEnergy(2) == 2 && m.S.energy == e0 + 2 && energyEv == 1, "AddEnergy adds energy");
                int added = m.AddEnergy(1000);
                Check(m.S.energy == m.MaxEnergy && added == m.MaxEnergy - (e0 + 2), "energy stops at MaxEnergy");
                Check(m.AddEnergy(5) == 0 && m.S.energy == m.MaxEnergy, "full energy gets nothing more");

                Check(m.AddResortValue(40) == 40 && m.S.resortValue == 40, "AddResortValue raises the value");
                Check(m.AddResortValue(-100) == -40 && m.S.resortValue == 0, "Resort Value never drops below 0");
                Check(valueEv == 2, "Resort Value changes are reported");

                // claim the rewards of a real wave
                cfg.waves = new[] { new WaveConfig { guests = 3, spacing = 20f, weights = new float[] { 1, 0, 0, 0, 0 } } };
                var w = new GameModel(cfg);
                var hud = go.AddComponent<HudView>();
                hud.Build(w);
                var screen = go.AddComponent<WaveCompleteView>();
                screen.Build(w, hud.Root);
                int claims = 0;
                w.RewardsClaimed += r => claims++;
                Check(!w.CanClaimRewards && !w.ClaimRewards(), "nothing to claim before a wave");

                w.StartWave();
                for (int i = 0; i < 50; i++) w.Tick(0.1f);
                Check(!w.ClaimRewards(), "nothing to claim during the wave");
                for (int i = 0; i < 5000 && !w.WaveComplete; i++) w.Tick(0.1f);

                var res = w.LastResult;
                var calc = RewardCalculator.Calculate(cfg, res.stats, res.satisfaction, 0);
                Check(calc.coins == res.reward.coins && calc.energy == res.reward.energy && calc.resortValue == res.reward.resortValue,
                    "RewardCalculator gives the same reward from the wave's numbers");
                Check(res.reward.coins > 0 && res.reward.energy > 0 && res.reward.resortValue > 0, "a good wave earns coins, energy and resort value");

                int coins = w.S.coins, energy = w.S.energy, value = w.S.resortValue;
                Check(w.CanClaimRewards && screen.ClaimButton.interactable, "rewards can be claimed on the Wave Complete screen");
                screen.ClaimButton.onClick.Invoke();
                Check(w.S.coins == coins + res.reward.coins, "Claim adds the Coins");
                Check(w.S.energy == Mathf.Min(w.MaxEnergy, energy + res.reward.energy), "Claim adds the Energy");
                Check(w.S.resortValue == value + res.reward.resortValue, "Claim updates the Resort Value");
                Check(hud.CoinsText.text == w.S.coins.ToString() && hud.EnergyText.text == w.S.energy.ToString()
                      && hud.ValueText.text == w.S.resortValue.ToString(), "HUD shows the new resources");
                Check(!screen.IsOpen && claims == 1, "screen closes after the claim");

                // the same reward only once
                int c1 = w.S.coins, e1 = w.S.energy, v1 = w.S.resortValue;
                Check(!w.ClaimRewards() && w.RewardsAlreadyClaimed && !w.CanClaimRewards, "second claim is refused");
                screen.Claim();
                Check(w.S.coins == c1 && w.S.energy == e1 && w.S.resortValue == v1 && claims == 1, "a second press adds nothing");
                Check(!screen.ClaimButton.interactable && screen.ClaimButton.GetComponentInChildren<UnityEngine.UI.Text>().text == "CLAIMED",
                    "button shows CLAIMED and is disabled");
            }
            finally { Dispose(go); Dispose(cfg); }
        }

        // ------------------------------------------------------------------ SCRUM-71

        /// <summary>Plays Wave 1 to Wave 8 one after another with the default config.</summary>
        static void AllWaves()
        {
            var cfg = UnityEngine.ScriptableObject.CreateInstance<GameConfig>();
            try
            {
                var m = new GameModel(cfg);
                Check(cfg.WaveCount == 8 && m.TotalWaves == 8, "the game has 8 predefined waves");
                Check(!m.CanGoToNextWave && !m.NextWave(), "no next wave before the first one is played");
                int relax = (int)NeedType.Relax, ocean = (int)NeedType.OceanView;
                int lastGuests = 0;

                for (int w = 0; w < 8; w++)
                {
                    var wc = cfg.Wave(w);
                    Check(m.WaveNumber == w + 1 && m.CanStartWave, $"wave {w + 1} waits for START WAVE");
                    Check(m.IsNeedActive(relax) == (w >= 3), $"wave {w + 1}: Pool {(w >= 3 ? "open" : "locked")}");
                    Check(m.IsNeedActive(ocean) == (w >= 6), $"wave {w + 1}: Bungalows {(w >= 6 ? "open" : "locked")}");

                    Check(m.StartWave(), $"wave {w + 1} starts");
                    Check(m.S.plans.Count == wc.guests && wc.guests >= lastGuests, $"wave {w + 1}: {wc.guests} guests, not fewer than before");
                    lastGuests = wc.guests;
                    bool needsOk = true, activeOk = true;
                    int requests = 0;
                    foreach (var p in m.S.plans)
                    {
                        int want = Mathf.Min(Mathf.Max(1, wc.minNeeds), m.OpenBuildings);
                        if (p.needs.Count < want || p.needs.Count > Mathf.Max(wc.minNeeds, wc.maxNeeds)) needsOk = false;
                        foreach (var n in p.needs) { if (!m.IsNeedActive(n)) activeOk = false; requests++; }
                    }
                    Check(needsOk, $"wave {w + 1}: {wc.minNeeds}-{wc.maxNeeds} needs per guest");
                    Check(activeOk, $"wave {w + 1}: guests ask only for open buildings");
                    int sum = 0;
                    foreach (var st in m.S.stats) sum += st.requested;
                    Check(sum == requests, $"wave {w + 1}: {requests} requests counted");

                    for (int i = 0; i < 30000 && !m.WaveComplete; i++) m.Tick(0.1f);
                    Check(m.WaveComplete && m.LastResult != null && m.LastResult.wave == w + 1, $"wave {w + 1} completes");
                    Check(m.AllGuestsDone || m.S.guests.Count == 0, $"wave {w + 1}: every guest served or gone");
                    Check(!m.NextWave(), $"wave {w + 1}: next wave waits for Claim Rewards");
                    Check(m.ClaimRewards() && m.NextWave(), $"wave {w + 1}: claim and go on");
                    Check(m.CompletedWaves == w + 1, $"{w + 1} wave(s) completed");
                    if (m.IsAreaForSale(relax))   // SCRUM-133: the Pool is bought when it is for sale
                    {
                        m.S.coins = Mathf.Max(m.S.coins, m.AreaPrice(relax));
                        Check(m.BuyArea(relax), $"after wave {w + 1}: Pool bought");
                    }
                }

                // after the predefined waves the last one repeats
                Check(m.WaveNumber == 9 && m.CanStartWave, "wave 9 is ready");
                Check(m.StartWave() && m.S.plans.Count == cfg.Wave(7).guests, "wave 9 repeats the setup of wave 8");
            }
            finally { Dispose(cfg); }
        }

        // ------------------------------------------------------------------ SCRUM-116

        static void UpgradeCoins()
        {
            var cfg = UnityEngine.ScriptableObject.CreateInstance<GameConfig>();
            var go = new GameObject("SelfTest_Upgrade");
            try
            {
                int bar = (int)NeedType.Drinks, relax = (int)NeedType.Relax;
                var m = new GameModel(cfg);
                int upgrades = 0, spent = 0;
                m.BuildingUpgraded += n => upgrades++;
                m.CoinsSpent += c => spent += c;

                Check(m.Level(bar) == 1 && m.MaxLevel == 3, "buildings start at level 1 of 3");
                int cost1 = m.UpgradeCost(bar);
                Check(cost1 == cfg.Need(bar).upgradeCostBase, $"level 2 of the Bar costs {cost1} coins");

                // not enough coins: nothing changes
                m.S.coins = cost1 - 1;
                Check(!m.HasCoinsForUpgrade(bar) && !m.CanUpgrade(bar) && m.CoinsMissingForUpgrade(bar) == 1, "1 coin missing is detected");
                Check(m.UpgradeBlockReason(bar).Contains("Not enough coins"), "the reason says coins are missing");
                float speed1 = m.Speed(bar);
                Check(!m.Upgrade(bar), "upgrade refused without enough coins");
                Check(m.S.coins == cost1 - 1 && m.Level(bar) == 1 && upgrades == 0 && spent == 0, "coins and level stay the same");
                Check(Mathf.Approximately(m.Speed(bar), speed1), "service stays the same");

                // exactly enough coins: upgrade, coins down to 0
                m.S.coins = cost1;
                int slots1 = m.Slots(bar);
                Check(m.CanUpgrade(bar) && m.UpgradeBlockReason(bar) == null, "exactly enough coins allow the upgrade");
                Check(m.Upgrade(bar), "upgrade to level 2");
                Check(m.S.coins == 0 && spent == cost1 && upgrades == 1 && m.Level(bar) == 2, "price taken, level 2");
                Check(m.Speed(bar) > speed1 && m.Slots(bar) > slots1, "level 2 serves faster and more guests at once");
                Check(m.ServiceTime(bar) < cfg.Need(bar).baseServiceTime, "a guest is served in less time");

                // the next level costs more
                int cost2 = m.UpgradeCost(bar);
                Check(cost2 > cost1, $"level 3 costs more ({cost2} coins)");
                m.S.coins = cost2 + 10;
                Check(m.Upgrade(bar) && m.S.coins == 10 && m.Level(bar) == 3, "upgrade to level 3 leaves the rest of the coins");

                // highest level
                m.S.coins = 100000;
                Check(m.IsMaxLevel(bar) && m.UpgradeCost(bar) == -1 && !m.CanUpgrade(bar) && !m.Upgrade(bar), "no upgrade past level 3");
                Check(m.S.coins == 100000 && upgrades == 2, "a refused upgrade takes nothing");

                // a locked area cannot be upgraded
                Check(!m.CanUpgrade(relax) && m.UpgradeBlockReason(relax) == "Area is locked", "locked Pool cannot be upgraded");

                // upgrade from the building panel
                var hud = go.AddComponent<HudView>();
                hud.Build(m);
                var panel = go.AddComponent<WorkerPanel>();
                int food = (int)NeedType.Food;
                panel.Build(m, hud.Root, () => food, d => { }, () => { }, () => { }, () => false);
                m.S.coins = 0;
                panel.Refresh();
                Check(panel.TitleText.text.Contains("Lv 1/3"), "panel shows the level");
                Check(!panel.UpgradeButton.interactable, "UPGRADE is disabled without coins");
                m.S.coins = m.UpgradeCost(food);
                panel.Refresh();
                Check(panel.UpgradeButton.interactable, "UPGRADE is enabled with enough coins");
                panel.UpgradeButton.onClick.Invoke();
                Check(m.Level(food) == 2 && m.S.coins == 0 && panel.TitleText.text.Contains("Lv 2/3"), "UPGRADE in the panel upgrades the Restaurant");
                Check(hud.CoinsText.text == "0", "HUD shows the coins after the upgrade");
            }
            finally { Dispose(go); Dispose(cfg); }
        }

        // ------------------------------------------------------------------ SCRUM-32

        /// <summary>The forecast of Wave 1 to Wave 8 matches the wave that really comes.</summary>
        static void ForecastWaves()
        {
            var cfg = UnityEngine.ScriptableObject.CreateInstance<GameConfig>();
            var go = new GameObject("SelfTest_Forecast");
            try
            {
                var m = new GameModel(cfg);
                var hud = go.AddComponent<HudView>();
                hud.Build(m);
                var panel = go.AddComponent<ForecastPanel>();
                panel.Build(m, hud.Root);
                int updates = 0;
                m.ForecastUpdated += f => updates++;

                for (int w = 0; w < 8; w++)
                {
                    var f = m.CurrentForecast;
                    Check(f.wave == w + 1 && ReferenceEquals(f, m.CurrentForecast), $"wave {w + 1}: forecast ready (and cached)");
                    Check(panel.IsVisible && panel.Shown == f && panel.Header.text == $"NEXT: WAVE {w + 1}", $"wave {w + 1}: panel shows the forecast");
                    Check(f.guests == cfg.Wave(w).guests && panel.GuestsText.text.StartsWith(f.guests + " guests"), $"wave {w + 1}: {f.guests} guests forecast");

                    bool sorted = true;
                    for (int i = 1; i < f.needs.Count; i++) if (f.needs[i].requests > f.needs[i - 1].requests) sorted = false;
                    Check(sorted && f.TopNeed == (f.needs.Count > 0 ? f.needs[0].need : -1), $"wave {w + 1}: most wanted need first");

                    bool rows = true;
                    for (int n = 0; n < Needs.Count; n++)
                    {
                        bool want = f.Requests(n) > 0;
                        if (panel.RowVisible(n) != want) rows = false;
                        if (want && (panel.RowCount(n) != "x" + f.Requests(n) || !m.IsNeedActive(n))) rows = false;
                    }
                    Check(rows, $"wave {w + 1}: a row with x N for every forecast need, only open buildings");

                    m.StartWave();
                    Check(!panel.IsVisible, $"wave {w + 1}: forecast hidden during the wave");
                    bool same = m.S.plans.Count == f.guests;
                    int total = 0;
                    for (int n = 0; n < Needs.Count; n++) { total += m.Stats(n).requested; if (m.Stats(n).requested != f.Requests(n)) same = false; }
                    Check(same && total == f.totalRequests, $"wave {w + 1}: the real wave has exactly the forecast requests ({total})");

                    for (int i = 0; i < 30000 && !m.WaveComplete; i++) m.Tick(0.1f);
                    int before = updates;
                    Check(m.ClaimRewards() && m.NextWave(), $"wave {w + 1}: done, next wave");
                    Check(updates == before + 1 && m.CurrentForecast.wave == w + 2, $"forecast updated for wave {w + 2}");
                }

                // an opened area changes the forecast: Pool needs appear from wave 4
                var m2 = new GameModel(cfg);
                bool poolBefore = false;
                for (int w = 0; w < 3; w++)
                {
                    if (m2.CurrentForecast.Requests((int)NeedType.Relax) > 0) poolBefore = true;
                    m2.StartWave();
                    for (int i = 0; i < 30000 && !m2.WaveComplete; i++) m2.Tick(0.1f);
                    m2.ClaimRewards(); m2.NextWave();
                }
                m2.S.coins = Mathf.Max(m2.S.coins, m2.AreaPrice((int)NeedType.Relax));
                Check(m2.BuyArea((int)NeedType.Relax), "Pool bought after wave 3");
                Check(!poolBefore, "no Pool requests while the Pool is locked");
                Check(m2.IsNeedActive((int)NeedType.Relax) && m2.CurrentForecast.Requests((int)NeedType.Relax) > 0, "wave 4 forecast includes the opened Pool");
            }
            finally { Dispose(go); Dispose(cfg); }
        }

        // ------------------------------------------------------------------ SCRUM-123

        /// <summary>Plays one wave with a rush at the Restaurant, claims the rewards and returns the model.</summary>
        static GameModel PlayRushAtFood(GameConfig cfg)
        {
            cfg.patience = 6f;
            cfg.waves = new[]
            {
                new WaveConfig { guests = 8, spacing = 0.2f, weights = new float[] { 0, 0, 1, 0, 0 } },
                new WaveConfig { guests = 5, spacing = 3f },
            };
            var m = new GameModel(cfg);
            m.StartWave();
            for (int i = 0; i < 30000 && !m.WaveComplete; i++) m.Tick(0.1f);
            return m;
        }

        static void SuggestionUpgradeNow()
        {
            var cfg = UnityEngine.ScriptableObject.CreateInstance<GameConfig>();
            var go = new GameObject("SelfTest_SuggestionNow");
            try
            {
                int food = (int)NeedType.Food;
                var m = PlayRushAtFood(cfg);
                var hud = go.AddComponent<HudView>();
                hud.Build(m);
                var view = go.AddComponent<UpgradeSuggestionView>();
                view.Build(m, hud.Root);
                Check(!view.IsOpen, "no suggestion before the next wave is ready");
                Check(m.LastResult.stats[food].failed > 0, "the rush lost guests at the Restaurant");

                int upgraded = -1;
                view.UpgradeNowPressed += n => upgraded = n;
                m.S.coins = 0;
                m.ClaimRewards();
                m.S.coins = 0;   // claimed coins are not enough on purpose
                m.NextWave();
                Check(m.SuggestedUpgrade() == food, "the Restaurant with lost guests is recommended");
                Check(view.IsOpen && view.SuggestedNeed == food, "suggestion opens for the Restaurant");
                Check(view.BodyText.text.Contains(cfg.Need(food).buildingName) && view.BodyText.text.Contains("guest"), "screen names the building and the reason");
                Check(view.LevelsText.text.Contains("Level 1") && view.LevelsText.text.Contains("Level 2"), "screen shows level 1 -> 2");
                Check(view.PriceText.text.Contains(m.UpgradeCost(food).ToString()) && view.PriceText.text.Contains("missing"), "price and missing coins shown");

                // without coins UPGRADE NOW does nothing
                Check(!view.UpgradeNowButton.interactable, "UPGRADE NOW disabled without coins");
                view.PressUpgradeNow();
                Check(view.IsOpen && m.Level(food) == 1 && upgraded == -1, "no upgrade, screen stays open");

                // with coins it upgrades through the upgrade system
                int cost = m.UpgradeCost(food);
                m.S.coins = cost + 5;
                view.Open();
                Check(view.UpgradeNowButton.interactable, "UPGRADE NOW enabled with enough coins");
                float speed = m.Speed(food);
                view.UpgradeNowButton.onClick.Invoke();
                Check(m.Level(food) == 2 && m.S.coins == 5 && upgraded == food, "Restaurant upgraded, price taken");
                Check(m.Speed(food) > speed && m.Slots(food) == m.SlotsAt(2), "level 2 service is active");
                Check(!view.IsOpen && hud.CoinsText.text == "5", "screen closed, HUD shows the coins");
            }
            finally { Dispose(go); Dispose(cfg); }
        }

        // ------------------------------------------------------------------ SCRUM-124

        static void SuggestionLater()
        {
            var cfg = UnityEngine.ScriptableObject.CreateInstance<GameConfig>();
            var go = new GameObject("SelfTest_SuggestionLater");
            try
            {
                var m = PlayRushAtFood(cfg);
                var hud = go.AddComponent<HudView>();
                hud.Build(m);
                var forecast = go.AddComponent<ForecastPanel>();
                forecast.Build(m, hud.Root);
                var view = go.AddComponent<UpgradeSuggestionView>();
                view.Build(m, hud.Root);
                int later = 0;
                view.LaterPressed += () => later++;

                m.ClaimRewards();
                m.NextWave();
                Check(view.IsOpen, "suggestion offered for wave 2");
                int coins = m.S.coins, level = m.Level((int)NeedType.Food);

                view.LaterButton.onClick.Invoke();
                Check(!view.IsOpen && later == 1 && view.PutOff, "LATER closes the suggestion");
                Check(m.S.coins == coins && m.Level((int)NeedType.Food) == level, "LATER upgrades nothing");
                Check(m.CanStartWave && forecast.IsVisible, "main view: START WAVE and the forecast are ready");
                view.Open();
                Check(!view.IsOpen, "not offered again before the next wave");

                // next wave: offered again
                m.StartWave();
                for (int i = 0; i < 30000 && !m.WaveComplete; i++) m.Tick(0.1f);
                m.ClaimRewards();
                m.NextWave();
                Check(view.IsOpen && !view.PutOff, "offered again after the next wave");
            }
            finally { Dispose(go); Dispose(cfg); }
        }

        // ------------------------------------------------------------------ SCRUM-178

        /// <summary>The result screen shows the Energy the player will really get (29/30 -> +1, 30/30 -> +0).</summary>
        static void EnergyRewardCap()
        {
            foreach (int start in new[] { 29, 30, 6 })
            {
                var cfg = UnityEngine.ScriptableObject.CreateInstance<GameConfig>();
                var go = new GameObject("SelfTest_EnergyCap");
                try
                {
                    cfg.waves = new[] { new WaveConfig { guests = 3, spacing = 20f, weights = new float[] { 1, 0, 0, 0, 0 } } };
                    var m = new GameModel(cfg);
                    var hud = go.AddComponent<HudView>();
                    hud.Build(m);
                    var screen = go.AddComponent<WaveCompleteView>();
                    screen.Build(m, hud.Root);
                    m.S.energy = start;
                    m.StartWave();
                    for (int i = 0; i < 5000 && !m.WaveComplete; i++) m.Tick(0.1f);

                    int reward = m.LastResult.reward.energy, expect = Mathf.Min(reward, m.MaxEnergy - start);
                    Check(reward == 3, $"{start}/{m.MaxEnergy}: a 3-star wave earns 3 Energy");
                    Check(m.EnergyToReceive(reward) == expect, $"{start}/{m.MaxEnergy}: player will get +{expect}");
                    Check(screen.EnergyReward.text.StartsWith("+" + expect), $"{start}/{m.MaxEnergy}: screen shows +{expect}");
                    Check(screen.EnergyReward.text.Contains("max") == (expect < reward), $"{start}/{m.MaxEnergy}: limit hint only when the limit cuts the reward");
                    screen.ClaimButton.onClick.Invoke();
                    Check(m.S.energy == start + expect && hud.EnergyText.text == m.S.energy.ToString(), $"{start}/{m.MaxEnergy}: HUD changes by exactly +{expect}");
                }
                finally { Dispose(go); Dispose(cfg); }
            }
        }

        // ------------------------------------------------------------------ SCRUM-130

        /// <summary>Plays the current wave to its end (short waves for the area tests).</summary>
        static void PlayWave(GameModel m)
        {
            m.StartWave();
            for (int i = 0; i < 30000 && !m.WaveComplete; i++) m.Tick(0.1f);
        }

        static void AreaMilestone()
        {
            var cfg = UnityEngine.ScriptableObject.CreateInstance<GameConfig>();
            try
            {
                cfg.waves = new[] { new WaveConfig { guests = 2, spacing = 0.5f } };
                int relax = (int)NeedType.Relax, ocean = (int)NeedType.OceanView, rooms = (int)NeedType.Rooms;
                var m = new GameModel(cfg);
                var opened = new System.Collections.Generic.List<int>();
                m.AreaUnlocked += n => opened.Add(n);

                // before the milestone
                Check(m.Area(rooms) == AreaState.Unlocked && m.MilestoneReached(rooms), "starting areas are open");
                Check(m.Area(relax) == AreaState.Locked && m.Area(ocean) == AreaState.Locked && m.LockedAreas().Count == 2, "Pool and Bungalows start locked");
                Check(m.MilestoneWave(relax) == 3 && !m.MilestoneReached(relax) && m.WavesToMilestone(relax) == 3, "Pool needs 3 completed waves");
                Check(m.MilestoneText(relax).Contains("0/3"), "milestone text shows 0/3");
                Check(!m.IsNeedActive(relax), "no Relax requests while the Pool is locked");

                for (int w = 1; w <= 2; w++)
                {
                    PlayWave(m);
                    Check(m.Area(relax) == AreaState.Locked && m.WavesToMilestone(relax) == 3 - w, $"after wave {w}: Pool still locked, {3 - w} wave(s) to go");
                    m.ClaimRewards(); m.NextWave();
                }
                Check(m.MilestoneText(relax).Contains("2/3") && opened.Count == 0, "2/3 and nothing opened yet");

                // the milestone wave
                PlayWave(m);
                Check(m.WaveComplete && m.CompletedWaves == 3 && m.MilestoneReached(relax), "wave 3 completed: milestone reached");
                Check(m.IsAreaForSale(relax) && opened.Count == 0, "Pool can be bought right after wave 3");
                Check(m.Area(ocean) == AreaState.Locked && m.WavesToMilestone(ocean) == 3, "Bungalows still locked (3 waves to go)");
                Check(m.UnlockReachedAreas().Count == 0, "an area is not offered twice");
                m.S.coins = Mathf.Max(m.S.coins, m.AreaPrice(relax));
                Check(m.BuyArea(relax) && m.Area(relax) == AreaState.Unlocked && opened.Count == 1 && opened[0] == relax, "Pool bought and open");
                m.ClaimRewards(); m.NextWave();
                Check(m.IsNeedActive(relax) && opened.Count == 1, "wave 4: Pool open, still one unlock");

                for (int w = 4; w <= 6; w++)
                {
                    Check(m.Area(ocean) == AreaState.Locked, $"before the end of wave {w}: Bungalows locked");
                    PlayWave(m);
                    if (w < 6) { m.ClaimRewards(); m.NextWave(); }
                }
                Check(m.Area(ocean) == AreaState.Unlocked && opened.Count == 2 && m.LockedAreas().Count == 0, "Bungalows open after wave 6, nothing locked any more");
            }
            finally { Dispose(cfg); }
        }

        // ------------------------------------------------------------------ SCRUM-137

        static void PoolUnlock()
        {
            var cfg = UnityEngine.ScriptableObject.CreateInstance<GameConfig>();
            var go = new GameObject("SelfTest_Pool");
            try
            {
                int relax = (int)NeedType.Relax;
                var shortWave = new WaveConfig { guests = 2, spacing = 0.5f };
                cfg.waves = new[] { shortWave, shortWave, shortWave,
                    new WaveConfig { guests = 3, spacing = 4f, weights = new float[] { 0, 0, 0, 1, 0 } } };   // wave 4 wants Relax
                var m = new GameModel(cfg);
                var hud = go.AddComponent<HudView>();
                hud.Build(m);
                var needs = go.AddComponent<NeedsPanel>();
                needs.Build(m, hud.Root);
                var screen = go.AddComponent<WaveCompleteView>();
                screen.Build(m, hud.Root);
                var panel = go.AddComponent<WorkerPanel>();
                panel.Build(m, hud.Root, () => relax, d => { }, () => { }, () => { }, () => false);
                int forSale = 0, bought = 0, activated = 0;
                m.AreaForSale += n => forSale++;
                m.AreaPurchased += n => bought++;
                m.NeedActivated += n => activated++;

                // waves 1-2: Pool locked
                for (int w = 1; w <= 2; w++)
                {
                    PlayWave(m);
                    Check(!m.IsAreaForSale(relax) && m.Area(relax) == AreaState.Locked, $"after wave {w}: Pool locked");
                    screen.ClaimButton.onClick.Invoke();
                }
                panel.Refresh();
                Check(panel.InfoText.text.Contains("complete wave 3 (2/3)") && !panel.BuyButton.gameObject.activeSelf, "Pool panel: milestone 2/3, no BUY");
                Check(!m.IsNeedActive(relax) && !needs.RowVisible(relax), "no Relax before the Pool");

                // wave 3 completes: the Pool is for sale
                PlayWave(m);
                Check(m.IsAreaForSale(relax) && forSale == 1 && m.Area(relax) == AreaState.Locked, "after wave 3: Pool for sale");
                Check(screen.NewAreaText.text.Contains("Pool") && screen.NewAreaText.text.Contains(m.AreaPrice(relax).ToString()), "Wave Complete announces the Pool and its price");
                screen.ClaimButton.onClick.Invoke();

                // not enough coins
                m.S.coins = m.AreaPrice(relax) - 1;
                panel.Refresh();
                Check(panel.BuyButton.gameObject.activeSelf && !panel.BuyButton.interactable && panel.InfoText.text.Contains("1 coins missing"), "BUY disabled, 1 coin missing");
                Check(!m.BuyArea(relax) && m.S.coins == m.AreaPrice(relax) - 1 && bought == 0, "Pool not bought without enough coins");

                // buy it from the panel
                m.S.coins = m.AreaPrice(relax) + 10;
                panel.Refresh();
                Check(panel.BuyButton.interactable, "BUY enabled with enough coins");
                panel.BuyButton.onClick.Invoke();
                Check(bought == 1 && m.S.coins == 10 && hud.CoinsText.text == "10", "Pool bought, 120 coins taken");
                Check(m.Area(relax) == AreaState.Unlocked && m.ActiveBuildings().Contains(relax) && m.Level(relax) == 1, "Pool is an active building, level 1");
                Check(m.IsNeedActive(relax) && m.IsNewNeed(relax) && activated == 1, "Relax need activated");
                Check(needs.RowVisible(relax) && needs.RowName(relax).Contains("NEW"), "Wave Needs Panel shows Relax as NEW");
                Check(m.CurrentForecast.Requests(relax) > 0, "the forecast of wave 4 has Relax requests");

                // wave 4: guests ask for Relax at the Pool
                m.StartWave();
                Check(m.Stats(relax).requested > 0, "wave 4: guests ask for Relax");
                for (int i = 0; i < 30000 && !m.WaveComplete; i++) m.Tick(0.1f);
                Check(m.Stats(relax).Resolved == m.Stats(relax).requested && m.Stats(relax).served > 0, "the Pool serves the Relax guests");
                Check(!m.IsNewNeed(relax) && !needs.RowName(relax).Contains("NEW"), "after wave 4 Relax is no longer new");
            }
            finally { Dispose(go); Dispose(cfg); }
        }
    }
}
