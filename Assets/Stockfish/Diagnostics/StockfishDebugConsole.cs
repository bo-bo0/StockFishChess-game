using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace StockFishChess.Stockfish.Diagnostics
{
    public sealed class StockfishDebugConsole : MonoBehaviour
    {
        [SerializeField, Range(20, 1000)] private int maximumDisplayedLines = 400;
        [SerializeField, Range(1000, 14000)] private int maximumDisplayedCharacters = 12000;
        private readonly ConcurrentQueue<string> incoming = new ConcurrentQueue<string>();
        private readonly Queue<string> lines = new Queue<string>();
        private StockfishEngine engine;
        private StockfishSimulator simulator;
        internal StockfishEngine Engine => engine;
        private CancellationTokenSource simulationCancellation;
        private Task simulationTask;
        private Text output, state, statistics;
        private InputField command, threads, hash, moveTime, depth, maxPlies, repetitions, fen;
        private ScrollRect logScroll;
        private Font font;
        private int queuedLines, displayedCharacters;
        private float nextRefresh;
        private bool closing;

        private void Awake()
        {
            engine = new StockfishEngine();
            simulator = new StockfishSimulator(engine);
            engine.RawResponse += Enqueue;
            CreateInterface();
            Enqueue("Stockfish native integration console. GPLv3; engine integration diagnostics only.");
        }

        private void Update()
        {
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + 0.1f;
            bool changed = false;
            int processed = 0;
            while (processed++ < 500 && incoming.TryDequeue(out string line))
            {
                Interlocked.Decrement(ref queuedLines);
                if (line.Length > 1000) line = line.Substring(0, 1000) + " …";
                lines.Enqueue(line); displayedCharacters += line.Length + 1;
                while (lines.Count > maximumDisplayedLines || displayedCharacters > maximumDisplayedCharacters)
                    displayedCharacters -= lines.Dequeue().Length + 1;
                changed = true;
            }
            if (changed)
            {
                output.text = string.Join("\n", lines);
                Canvas.ForceUpdateCanvases();
                logScroll.verticalNormalizedPosition = 0;
            }
            state.text = $"{engine.Version} | {(engine.IsSearching ? "Searching" : engine.IsInitialized ? "Ready" : "Offline")} | Dropped native info: {engine.DroppedNativeInfoLines}\n{engine.LastError}";
            SimulationStatus s = simulator.Status;
            UciInfo info = s.LatestSearch?.Analysis;
            string score = info?.Mate.HasValue == true ? $"mate {info.Mate}" : info?.Centipawns.HasValue == true ? $"{info.Centipawns} cp" : "—";
            string moveText = s.Moves.Length > 1500 ? "… " + s.Moves.Substring(s.Moves.Length - 1500) : s.Moves;
            statistics.text = $"Simulator: {s.State} | Runs: {s.CompletedSimulations} | Plies: {s.HalfMoves} (total {s.TotalHalfMoves})\n"
                + $"Last: {s.LatestMove} | Depth: {info?.Depth} | Score (side to move): {score} | Nodes: {info?.Nodes} | NPS: {info?.NodesPerSecond}\n"
                + $"Average: {s.AverageSearchMilliseconds:F1} ms/move | {s.Error}\n{moveText}";
        }

        private void Enqueue(string line)
        {
            incoming.Enqueue(line);
            Interlocked.Increment(ref queuedLines);
            while (Volatile.Read(ref queuedLines) > maximumDisplayedLines * 2 && incoming.TryDequeue(out _))
                Interlocked.Decrement(ref queuedLines);
        }

        private async void Execute(Func<Task> operation, bool allowDuringSimulation = false)
        {
            try
            {
                if (closing) return;
                if (simulator.IsRunning && !allowDuringSimulation) throw new InvalidOperationException("Stop the simulation before issuing manual commands.");
                await operation();
            }
            catch (OperationCanceledException) { Enqueue("Operation cancelled."); }
            catch (Exception ex) { Enqueue("ERROR: " + ex.Message); }
        }

        private Task Send(string text)
        {
            Enqueue("> " + text);
            return engine.SendCommandAsync(text);
        }

        private static int Integer(InputField field, int minimum, int maximum)
        {
            if (!int.TryParse(field.text, out int value) || value < minimum || value > maximum)
                throw new ArgumentException($"Enter a value between {minimum} and {maximum}: {field.text}");
            return value;
        }

        private async Task Configure()
        {
            await engine.SetThreadsAsync(Integer(threads, 1, 32));
            await engine.SetHashAsync(Integer(hash, 1, 256));
        }

        private async Task StartSimulation()
        {
            if (simulationTask != null && !simulationTask.IsCompleted) throw new InvalidOperationException("Simulation already running.");
            var settings = new SimulationSettings
            {
                MoveTimeMilliseconds = Integer(moveTime, 1, 86400000), Depth = Integer(depth, 0, 128),
                MaxHalfMoves = Integer(maxPlies, 1, 10000), Simulations = Integer(repetitions, 1, 10000),
                StartingFen = fen.text.Trim(), Threads = Integer(threads, 1, 32), HashMegabytes = Integer(hash, 1, 256)
            };
            simulationCancellation?.Dispose();
            simulationCancellation = new CancellationTokenSource();
            simulationTask = simulator.RunAsync(settings, simulationCancellation.Token);
            await simulationTask;
        }

        private void StopWork()
        {
            simulationCancellation?.Cancel();
            if (engine.IsInitialized) engine.Stop();
        }

        private async Task Shutdown()
        {
            simulationCancellation?.Cancel();
            await engine.ShutdownAsync();
            if (simulationTask != null)
                try { await simulationTask; } catch (OperationCanceledException) { }
            Enqueue("Stockfish shut down.");
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) Execute(() => { StopWork(); return Task.CompletedTask; }, true);
        }

        private void OnDestroy()
        {
            closing = true;
            simulationCancellation?.Cancel();
            engine.RawResponse -= Enqueue;
            engine.Dispose();
            simulationCancellation?.Dispose();
        }

        private void CreateInterface()
        {
            if (Camera.main == null)
            {
                var cameraObject = new GameObject("Stockfish UI Camera", typeof(Camera));
                cameraObject.transform.SetParent(transform, false);
                cameraObject.tag = "MainCamera";
                var camera = cameraObject.GetComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.05f, .06f, .08f);
                camera.orthographic = true;
            }
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvasObject = new GameObject("Stockfish Debug UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1000, 1600);
            scaler.matchWidthOrHeight = 0;
            if (EventSystem.current == null)
            {
                var eventObject = new GameObject("Stockfish EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                eventObject.transform.SetParent(transform, false);
                eventObject.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            var background = Panel("Background", canvasObject.transform, new Color(0.07f, 0.085f, 0.11f));
            Stretch(background);
            var page = CreateScroll("Page", background.transform, out RectTransform content);
            Stretch(page.GetComponent<RectTransform>(), 20);
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 10; layout.padding = new RectOffset(6, 24, 30, 30);
            layout.childControlWidth = true; layout.childControlHeight = true; layout.childForceExpandHeight = false;
            var fit = content.gameObject.AddComponent<ContentSizeFitter>(); fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            Label(content, "STOCKFISH — UCI DIAGNOSTICS", 38, 28);
            state = Label(content, "Offline", 65, 21);
            var row = Row(content);
            Button(row, "Initialize", () => Execute(() => engine.InitializeAsync()));
            Button(row, "Shutdown", () => Execute(Shutdown, true));
            Button(row, "Stop", () => Execute(() => { StopWork(); return Task.CompletedTask; }, true));
            Button(row, "Clear log", Clear);
            row = Row(content);
            command = Input(row, "UCI command", "uci", false, 4);
            Button(row, "Send", () => Execute(() => Send(command.text)));
            row = Row(content);
            foreach (string preset in new[] { "uci", "isready", "ucinewgame", "position startpos" })
            {
                string captured = preset;
                Button(row, preset, () => Execute(() => Send(captured)));
            }
            row = Row(content);
            Button(row, "After e4 e5", () => Execute(() => Send("position startpos moves e2e4 e7e5")));
            Button(row, "Checkmate FEN", () => Execute(() => Send("position fen 7k/6Q1/6K1/8/8/8/8/8 b - - 0 1")));
            Button(row, "Single move FEN", () => Execute(() => Send("position fen 7k/8/5K2/6Q1/8/8/8/8 b - - 0 1")));
            row = Row(content);
            Label(row, "Threads", 52); threads = Input(row, "1–32", "1", true);
            Label(row, "Hash MB", 52); hash = Input(row, "1–256", "16", true);
            Button(row, "Apply options", () => Execute(Configure));
            row = Row(content);
            Label(row, "Time ms", 52); moveTime = Input(row, "Milliseconds", "500", true);
            Label(row, "Depth", 52); depth = Input(row, "0 = time", "0", true);
            Button(row, "Search", () => Execute(async () =>
            {
                int d = Integer(depth, 0, 128);
                if (d > 0) await engine.SearchDepthAsync(d);
                else await engine.GetBestMoveAsync(Integer(moveTime, 1, 86400000));
            }));
            Button(row, "Infinite", () => Execute(async () => { await engine.SearchInfiniteAsync(); }));
            Label(content, "SELF-PLAY SIMULATOR (depth 0 uses time per move)", 35, 23);
            row = Row(content);
            Label(row, "Max plies", 52); maxPlies = Input(row, "Half-moves", "200", true);
            Label(row, "Runs", 52); repetitions = Input(row, "Simulations", "1", true);
            Button(row, "Start / restart", () => Execute(StartSimulation));
            row = Row(content);
            fen = Input(row, "Optional starting FEN (empty = startpos)", "", false, 4);
            Button(row, "Set FEN", () => Execute(() => engine.SetPositionAsync(fen.text)));
            var statsScroll = CreateScroll("Simulation statistics", content, out RectTransform statsContent);
            var statsElement = statsScroll.gameObject.AddComponent<LayoutElement>(); statsElement.preferredHeight = 200; statsElement.minHeight = 200;
            statistics = Text("Statistics", statsContent, "Simulator: Idle", 20);
            var statsLayout = statsContent.gameObject.AddComponent<VerticalLayoutGroup>();
            statsLayout.childControlWidth = true; statsLayout.childControlHeight = true; statsLayout.childForceExpandHeight = false;
            var statsFit = statsContent.gameObject.AddComponent<ContentSizeFitter>(); statsFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Label(content, "RAW ENGINE RESPONSES", 35, 23);
            logScroll = CreateScroll("Engine log", content, out RectTransform logContent);
            var logElement = logScroll.gameObject.AddComponent<LayoutElement>(); logElement.preferredHeight = 430; logElement.minHeight = 430;
            output = Text("Output", logContent, "", 19);
            Stretch(output.rectTransform, 8);
            var outputLayout = logContent.gameObject.AddComponent<VerticalLayoutGroup>();
            outputLayout.childControlWidth = true; outputLayout.childControlHeight = true; outputLayout.childForceExpandHeight = false;
            var logFit = logContent.gameObject.AddComponent<ContentSizeFitter>(); logFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        private void Clear()
        {
            while (incoming.TryDequeue(out _)) Interlocked.Decrement(ref queuedLines);
            lines.Clear(); displayedCharacters = 0; output.text = "";
        }

        private RectTransform Panel(string name, Transform parent, Color color)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(parent, false); obj.GetComponent<Image>().color = color;
            return obj.GetComponent<RectTransform>();
        }

        private Transform Row(Transform parent)
        {
            var obj = new GameObject("Controls", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            obj.transform.SetParent(parent, false);
            var group = obj.GetComponent<HorizontalLayoutGroup>(); group.spacing = 10; group.childControlHeight = true;
            group.childControlWidth = true; group.childForceExpandWidth = true;
            obj.GetComponent<LayoutElement>().preferredHeight = 55;
            return obj.transform;
        }

        private Text Text(string name, Transform parent, string value, int size)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Text)); obj.transform.SetParent(parent, false);
            var text = obj.GetComponent<Text>(); text.font = font; text.fontSize = size; text.color = new Color(.92f, .95f, 1);
            text.text = value; text.supportRichText = false; text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private Text Label(Transform parent, string value, float height, int size = 21)
        {
            var text = Text("Label", parent, value, size);
            var element = text.gameObject.AddComponent<LayoutElement>(); element.preferredHeight = height; element.flexibleWidth = 1;
            return text;
        }

        private void Button(Transform parent, string title, Action clicked)
        {
            var rect = Panel(title, parent, new Color(.17f, .26f, .36f));
            var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = rect.GetComponent<Image>();
            var label = Text("Title", rect, title, 22); label.alignment = TextAnchor.MiddleCenter; Stretch(label.rectTransform, 4);
            rect.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            button.onClick.AddListener(() => clicked());
        }

        private InputField Input(Transform parent, string placeholder, string value, bool numeric, float width = 1)
        {
            var rect = Panel("Input", parent, new Color(.12f, .15f, .2f));
            var field = rect.gameObject.AddComponent<InputField>(); field.targetGraphic = rect.GetComponent<Image>();
            var label = Text("Value", rect, "", 22); label.alignment = TextAnchor.MiddleLeft; Stretch(label.rectTransform, 10);
            var hint = Text("Placeholder", rect, placeholder, 20); hint.color = new Color(.55f, .6f, .67f); Stretch(hint.rectTransform, 10);
            field.textComponent = label; field.placeholder = hint; field.text = value;
            field.characterLimit = numeric ? 8 : 65535;
            if (numeric) field.contentType = InputField.ContentType.IntegerNumber;
            rect.gameObject.AddComponent<LayoutElement>().flexibleWidth = width;
            return field;
        }

        private ScrollRect CreateScroll(string name, Transform parent, out RectTransform content)
        {
            var rect = Panel(name, parent, new Color(.05f, .06f, .08f));
            var scroll = rect.gameObject.AddComponent<ScrollRect>(); scroll.horizontal = false;
            var viewport = Panel("Viewport", rect, Color.clear); Stretch(viewport); viewport.gameObject.AddComponent<RectMask2D>();
            content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(viewport, false); content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f, 1); content.sizeDelta = Vector2.zero;
            scroll.viewport = viewport; scroll.content = content; scroll.movementType = ScrollRect.MovementType.Clamped;
            return scroll;
        }

        private static void Stretch(RectTransform rect, float inset = 0)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, inset); rect.offsetMax = new Vector2(-inset, -inset);
        }
    }
}
