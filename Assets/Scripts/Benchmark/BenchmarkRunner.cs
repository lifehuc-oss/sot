using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

/// <summary>
/// Детерминированный модуль замеров для Release и Development сборок.
/// Активируется ТОЛЬКО при наличии аргумента --bench в командной строке.
/// Идентичен между версиями v1.0-before и v2.0-after.
/// </summary>
public class BenchmarkRunner : MonoBehaviour
{
    private const int SegmentsCount = 6;
    private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static Stopwatch startupStopwatch;
    private static bool benchmarkModeActive;
    private static double timeToFirstFrameMs = -1.0;

    // Параметры командной строки
    private int runIndex = 1;
    private string tagName = "run";
    private string outputDir;
    private int targetWidth = 1920;
    private int targetHeight = 1080;
    private int warmupFrames = 60;
    private int measuredFrames = 600;

    // Сценовые ссылки
    private Camera benchCamera;
    private Transform cameraRigTransform;
    private PlayerController playerController;
    private InteractionController interactionController;

    // Контрольные точки детерминированного облёта комнаты (6 сегментов)
    private struct Waypoint
    {
        public Vector3 Position;
        public Vector3 LookTarget;
    }

    private Waypoint[] routeWaypoints;

    // Таймеры и рекордеры
    private Stopwatch frameStopwatch;
    private FrameTiming[] frameTimings = new FrameTiming[1];
    private ProfilerRecorder drawCallsRec;
    private ProfilerRecorder setPassRec;
    private ProfilerRecorder batchesRec;
    private ProfilerRecorder trianglesRec;
    private ProfilerRecorder gcAllocRec;
    private ProfilerRecorder mainThreadRec;
    private ProfilerRecorder renderThreadRec;
    private ProfilerRecorder totalUsedMemRec;
    private ProfilerRecorder textureMemRec;
    private ProfilerRecorder audioMemRec;

    // Буфер записей (предварительно выделенный, чтобы сам бенчмарк не создавал GC!)
    private struct FrameSample
    {
        public int FrameIndex;
        public int Segment;
        public double FrameMs;
        public double CpuTimingMs;
        public double GpuTimingMs;
        public double MainThreadMs;
        public double RenderThreadMs;
        public long DrawCalls;
        public long SetPassCalls;
        public long Batches;
        public long Triangles;
        public long GcAllocBytes;
        public int GcGen0Delta;
        public int GcGen1Delta;
        public int GcGen2Delta;
        public long ManagedMemBytes;
        public long UnityAllocBytes;
        public long WorkingSetBytes;
        public long TotalUsedMemBytes;
        public long TextureMemBytes;
        public long AudioMemBytes;
    }

    private FrameSample[] samples;
    private int totalFramesProcessed;
    private int measuredCount;
    private int prevGen0;
    private int prevGen1;
    private int prevGen2;
    private bool firstFrameRecorded;
    private bool finished;
    private bool isInitialized;
    private Process currentProcess;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void BootstrapBeforeSceneLoad()
    {
        startupStopwatch = Stopwatch.StartNew();
        benchmarkModeActive = HasCommandLineFlag("--bench");
        if (!benchmarkModeActive)
        {
            return;
        }

        GameObject host = new GameObject("BenchmarkRunner_Host");
        DontDestroyOnLoad(host);
        host.AddComponent<BenchmarkRunner>();
    }

    private void Awake()
    {
        ParseArguments();
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        Screen.SetResolution(targetWidth, targetHeight, FullScreenMode.Windowed);

        samples = new FrameSample[measuredFrames];
        BuildRoute();
        StartRecorders();
        currentProcess = Process.GetCurrentProcess();

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        SetupSceneForBenchmark();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        DisposeRecorders();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        SetupSceneForBenchmark();
    }

    private void SetupSceneForBenchmark()
    {
        if (isInitialized)
        {
            return;
        }

        playerController = FindFirstObjectByType<PlayerController>();
        interactionController = FindFirstObjectByType<InteractionController>();

        if (playerController != null)
        {
            playerController.SetControlEnabled(false);
            playerController.enabled = false;
        }

        // Оставляем InteractionController включённым, чтобы замерить реальную стоимость рейкаста в Update()!
        if (interactionController != null)
        {
            interactionController.SetInteractionEnabled(true);
        }

        // Переводим комнату в активную фазу Эскалации с горящим огнём и ожидающими сообщениями
        RoomStateManager rsm = FindFirstObjectByType<RoomStateManager>();
        if (rsm != null)
        {
            rsm.SetPhase(RoomPhase.Escalation);
        }

        FireController fc = FindFirstObjectByType<FireController>();
        if (fc != null)
        {
            fc.AddFire(65f);
        }

        benchCamera = Camera.main;
        if (benchCamera == null)
        {
            benchCamera = FindFirstObjectByType<Camera>();
        }

        if (benchCamera != null)
        {
            // Отвязываем камеру на время бенчмарка, чтобы задавать точную мировую траекторию
            cameraRigTransform = benchCamera.transform;
            cameraRigTransform.SetParent(null, true);
            ApplyCameraPose(0f);
        }

        Directory.CreateDirectory(outputDir);

        prevGen0 = GC.CollectionCount(0);
        prevGen1 = GC.CollectionCount(1);
        prevGen2 = GC.CollectionCount(2);
        frameStopwatch = Stopwatch.StartNew();
        isInitialized = true;
    }

    private void Update()
    {
        if (!isInitialized || finished)
        {
            return;
        }

        if (!firstFrameRecorded)
        {
            firstFrameRecorded = true;
            timeToFirstFrameMs = startupStopwatch != null ? startupStopwatch.Elapsed.TotalMilliseconds : 0.0;
            frameStopwatch.Restart();
            return;
        }

        double frameMs = frameStopwatch.Elapsed.TotalMilliseconds;
        frameStopwatch.Restart();

        FrameTimingManager.CaptureFrameTimings();
        uint timingCount = FrameTimingManager.GetLatestTimings(1, frameTimings);
        double cpuTiming = (timingCount > 0 && frameTimings[0].cpuFrameTime > 0.0) ? frameTimings[0].cpuFrameTime : -1.0;
        double gpuTiming = (timingCount > 0 && frameTimings[0].gpuFrameTime > 0.0) ? frameTimings[0].gpuFrameTime : -1.0;

        totalFramesProcessed++;

        if (totalFramesProcessed <= warmupFrames)
        {
            ApplyCameraPose(0f);
            prevGen0 = GC.CollectionCount(0);
            prevGen1 = GC.CollectionCount(1);
            prevGen2 = GC.CollectionCount(2);
            return;
        }

        int idx = measuredCount;
        if (idx >= measuredFrames)
        {
            FinishBenchmark();
            return;
        }

        float normT = measuredFrames > 1 ? (float)idx / (measuredFrames - 1) : 0f;
        ApplyCameraPose(normT);

        int seg = Mathf.Clamp((int)(normT * SegmentsCount) + 1, 1, SegmentsCount);

        int g0 = GC.CollectionCount(0);
        int g1 = GC.CollectionCount(1);
        int g2 = GC.CollectionCount(2);

        long workingSet = -1;
        try
        {
            currentProcess.Refresh();
            workingSet = currentProcess.WorkingSet64;
        }
        catch
        {
            workingSet = -1;
        }

        samples[idx] = new FrameSample
        {
            FrameIndex = idx,
            Segment = seg,
            FrameMs = frameMs,
            CpuTimingMs = cpuTiming,
            GpuTimingMs = gpuTiming,
            MainThreadMs = ReadNanosecondsAsMs(mainThreadRec),
            RenderThreadMs = ReadNanosecondsAsMs(renderThreadRec),
            DrawCalls = ReadRecorderLong(drawCallsRec),
            SetPassCalls = ReadRecorderLong(setPassRec),
            Batches = ReadRecorderLong(batchesRec),
            Triangles = ReadRecorderLong(trianglesRec),
            GcAllocBytes = ReadRecorderLong(gcAllocRec),
            GcGen0Delta = g0 - prevGen0,
            GcGen1Delta = g1 - prevGen1,
            GcGen2Delta = g2 - prevGen2,
            ManagedMemBytes = GC.GetTotalMemory(false),
            UnityAllocBytes = Profiler.GetTotalAllocatedMemoryLong(),
            WorkingSetBytes = workingSet,
            TotalUsedMemBytes = ReadRecorderLong(totalUsedMemRec),
            TextureMemBytes = ReadRecorderLong(textureMemRec),
            AudioMemBytes = ReadRecorderLong(audioMemRec)
        };

        prevGen0 = g0;
        prevGen1 = g1;
        prevGen2 = g2;

        // Автоматические контрольные скриншоты на идентичных точках маршрута
        if (idx == 2)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(outputDir, "start.png"));
        }
        else if (idx == measuredFrames / 2)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(outputDir, "mid.png"));
        }
        else if (idx == measuredFrames - 5)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(outputDir, "end.png"));
        }

        measuredCount++;

        if (measuredCount >= measuredFrames)
        {
            FinishBenchmark();
        }
    }

    private void FinishBenchmark()
    {
        if (finished)
        {
            return;
        }

        finished = true;
        WriteResults();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit(0);
#endif
    }

    private void WriteResults()
    {
        string framesPath = Path.Combine(outputDir, string.Format(Inv, "frames_{0}_run{1}.csv", tagName, runIndex));
        StringBuilder sb = new StringBuilder(measuredFrames * 160);
        sb.AppendLine("frame_index,segment,frame_ms,cpu_timing_ms,gpu_timing_ms,main_thread_ms,render_thread_ms,draw_calls,setpass_calls,batches,triangles,gc_alloc_bytes,gc_gen0_delta,gc_gen1_delta,gc_gen2_delta,managed_mem_bytes,unity_alloc_bytes,working_set_bytes,total_used_mem_bytes,texture_mem_bytes,audio_mem_bytes");

        double[] frameMsList = new double[measuredCount];
        double sumFrameMs = 0.0;
        int over16 = 0;
        int over33 = 0;
        int totalGen0 = 0;

        double[] segSumMs = new double[SegmentsCount];
        int[] segCount = new int[SegmentsCount];

        long peakWorkingSet = -1;
        long peakUnityAlloc = -1;
        long peakTotalUsed = -1;
        long peakTexMem = -1;
        long peakAudioMem = -1;

        double sumDrawCalls = 0; int cntDrawCalls = 0;
        double sumSetPass = 0; int cntSetPass = 0;
        double sumBatches = 0; int cntBatches = 0;
        double sumTriangles = 0; int cntTriangles = 0;
        double sumGcAlloc = 0; int cntGcAlloc = 0;
        double sumMainMs = 0; int cntMainMs = 0;
        double sumRenderMs = 0; int cntRenderMs = 0;

        for (int i = 0; i < measuredCount; i++)
        {
            FrameSample s = samples[i];
            frameMsList[i] = s.FrameMs;
            sumFrameMs += s.FrameMs;
            if (s.FrameMs > 16.6667) over16++;
            if (s.FrameMs > 33.3333) over33++;
            totalGen0 += s.GcGen0Delta;

            int segIdx = Mathf.Clamp(s.Segment - 1, 0, SegmentsCount - 1);
            segSumMs[segIdx] += s.FrameMs;
            segCount[segIdx]++;

            if (s.WorkingSetBytes > peakWorkingSet) peakWorkingSet = s.WorkingSetBytes;
            if (s.UnityAllocBytes > peakUnityAlloc) peakUnityAlloc = s.UnityAllocBytes;
            if (s.TotalUsedMemBytes > peakTotalUsed) peakTotalUsed = s.TotalUsedMemBytes;
            if (s.TextureMemBytes > peakTexMem) peakTexMem = s.TextureMemBytes;
            if (s.AudioMemBytes > peakAudioMem) peakAudioMem = s.AudioMemBytes;

            if (s.DrawCalls >= 0) { sumDrawCalls += s.DrawCalls; cntDrawCalls++; }
            if (s.SetPassCalls >= 0) { sumSetPass += s.SetPassCalls; cntSetPass++; }
            if (s.Batches >= 0) { sumBatches += s.Batches; cntBatches++; }
            if (s.Triangles >= 0) { sumTriangles += s.Triangles; cntTriangles++; }
            if (s.GcAllocBytes >= 0) { sumGcAlloc += s.GcAllocBytes; cntGcAlloc++; }
            if (s.MainThreadMs >= 0) { sumMainMs += s.MainThreadMs; cntMainMs++; }
            if (s.RenderThreadMs >= 0) { sumRenderMs += s.RenderThreadMs; cntRenderMs++; }

            sb.Append(s.FrameIndex).Append(',')
              .Append(s.Segment).Append(',')
              .Append(s.FrameMs.ToString("F4", Inv)).Append(',')
              .Append(FmtDouble(s.CpuTimingMs)).Append(',')
              .Append(FmtDouble(s.GpuTimingMs)).Append(',')
              .Append(FmtDouble(s.MainThreadMs)).Append(',')
              .Append(FmtDouble(s.RenderThreadMs)).Append(',')
              .Append(FmtLong(s.DrawCalls)).Append(',')
              .Append(FmtLong(s.SetPassCalls)).Append(',')
              .Append(FmtLong(s.Batches)).Append(',')
              .Append(FmtLong(s.Triangles)).Append(',')
              .Append(FmtLong(s.GcAllocBytes)).Append(',')
              .Append(s.GcGen0Delta).Append(',')
              .Append(s.GcGen1Delta).Append(',')
              .Append(s.GcGen2Delta).Append(',')
              .Append(s.ManagedMemBytes).Append(',')
              .Append(s.UnityAllocBytes).Append(',')
              .Append(FmtLong(s.WorkingSetBytes)).Append(',')
              .Append(FmtLong(s.TotalUsedMemBytes)).Append(',')
              .Append(FmtLong(s.TextureMemBytes)).Append(',')
              .Append(FmtLong(s.AudioMemBytes)).AppendLine();
        }

        File.WriteAllText(framesPath, sb.ToString(), Utf8NoBom);

        Array.Sort(frameMsList);
        double meanFrameMs = measuredCount > 0 ? sumFrameMs / measuredCount : 0.0;
        double meanFps = meanFrameMs > 0.0 ? 1000.0 / meanFrameMs : 0.0;
        double medianMs = Percentile(frameMsList, 0.50);
        double p95Ms = Percentile(frameMsList, 0.95);
        double p99Ms = Percentile(frameMsList, 0.99);

        int worstSeg = 1;
        double worstSegMs = -1.0;
        for (int k = 0; k < SegmentsCount; k++)
        {
            double avg = segCount[k] > 0 ? segSumMs[k] / segCount[k] : 0.0;
            if (avg > worstSegMs)
            {
                worstSegMs = avg;
                worstSeg = k + 1;
            }
        }

        string buildType = UnityEngine.Debug.isDebugBuild ? "Development" : "Release";

        string summaryCsvPath = Path.Combine(outputDir, string.Format(Inv, "summary_{0}_run{1}.csv", tagName, runIndex));
        StringBuilder sumCsv = new StringBuilder();
        sumCsv.AppendLine("tag,run,build_type,resolution,warmup_frames,measured_frames,time_to_first_frame_ms,mean_fps,mean_frame_ms,median_frame_ms,p95_frame_ms,p99_frame_ms,frames_over_16_67ms,frames_over_33_33ms,worst_segment,worst_segment_ms,gc_gen0_collections,mean_main_thread_ms,mean_render_thread_ms,mean_draw_calls,mean_setpass_calls,mean_batches,mean_triangles,mean_gc_alloc_bytes,peak_working_set_mb,peak_unity_alloc_mb,peak_total_used_mb,peak_texture_mem_mb,peak_audio_mem_mb");
        sumCsv.Append(tagName).Append(',')
              .Append(runIndex).Append(',')
              .Append(buildType).Append(',')
              .Append(targetWidth).Append('x').Append(targetHeight).Append(',')
              .Append(warmupFrames).Append(',')
              .Append(measuredCount).Append(',')
              .Append(timeToFirstFrameMs.ToString("F2", Inv)).Append(',')
              .Append(meanFps.ToString("F2", Inv)).Append(',')
              .Append(meanFrameMs.ToString("F4", Inv)).Append(',')
              .Append(medianMs.ToString("F4", Inv)).Append(',')
              .Append(p95Ms.ToString("F4", Inv)).Append(',')
              .Append(p99Ms.ToString("F4", Inv)).Append(',')
              .Append(over16).Append(',')
              .Append(over33).Append(',')
              .Append(worstSeg).Append(',')
              .Append(worstSegMs.ToString("F4", Inv)).Append(',')
              .Append(totalGen0).Append(',')
              .Append(cntMainMs > 0 ? (sumMainMs / cntMainMs).ToString("F4", Inv) : "N/A").Append(',')
              .Append(cntRenderMs > 0 ? (sumRenderMs / cntRenderMs).ToString("F4", Inv) : "N/A").Append(',')
              .Append(cntDrawCalls > 0 ? (sumDrawCalls / cntDrawCalls).ToString("F1", Inv) : "N/A").Append(',')
              .Append(cntSetPass > 0 ? (sumSetPass / cntSetPass).ToString("F1", Inv) : "N/A").Append(',')
              .Append(cntBatches > 0 ? (sumBatches / cntBatches).ToString("F1", Inv) : "N/A").Append(',')
              .Append(cntTriangles > 0 ? (sumTriangles / cntTriangles).ToString("F1", Inv) : "N/A").Append(',')
              .Append(cntGcAlloc > 0 ? (sumGcAlloc / cntGcAlloc).ToString("F1", Inv) : "N/A").Append(',')
              .Append(BytesToMbString(peakWorkingSet)).Append(',')
              .Append(BytesToMbString(peakUnityAlloc)).Append(',')
              .Append(BytesToMbString(peakTotalUsed)).Append(',')
              .Append(BytesToMbString(peakTexMem)).Append(',')
              .Append(BytesToMbString(peakAudioMem)).AppendLine();
        File.WriteAllText(summaryCsvPath, sumCsv.ToString(), Utf8NoBom);
    }

    private void BuildRoute()
    {
        // 7 контрольных точек = 6 равных сегментов по комнате Level1_Telegraph
        routeWaypoints = new Waypoint[]
        {
            new Waypoint { Position = new Vector3(0.0f, 1.75f, -4.4f),  LookTarget = new Vector3(0.0f, 1.25f, 3.2f) },  // Старт: общий план комнаты и стола с телеграфом
            new Waypoint { Position = new Vector3(-3.6f, 1.70f, -3.2f), LookTarget = new Vector3(1.8f, 1.30f, 2.8f) },  // Сегмент 1→2: взгляд на телеграф, окно с огнём и полки
            new Waypoint { Position = new Vector3(-4.0f, 1.65f, 1.4f),  LookTarget = new Vector3(2.8f, 1.20f, 1.8f) },  // Сегмент 2→3: проход мимо мольберта и очага огня
            new Waypoint { Position = new Vector3(-0.6f, 1.85f, 3.4f),  LookTarget = new Vector3(0.4f, 1.15f, -2.5f) }, // Сегмент 3→4: крупный план стола, книг и всей комнаты (mid.png)
            new Waypoint { Position = new Vector3(3.8f, 1.70f, 2.2f),   LookTarget = new Vector3(-2.6f, 1.25f, 0.8f) }, // Сегмент 4→5: правая стена с книжным шкафом и паровозом
            new Waypoint { Position = new Vector3(3.4f, 1.65f, -3.0f),  LookTarget = new Vector3(-1.5f, 1.30f, 2.6f) }, // Сегмент 5→6: диагональный вид через очаги огня к окну
            new Waypoint { Position = new Vector3(0.0f, 1.75f, -4.4f),  LookTarget = new Vector3(0.0f, 1.25f, 3.2f) }   // Финиш (end.png)
        };
    }

    private void ApplyCameraPose(float normT)
    {
        if (cameraRigTransform == null || routeWaypoints == null || routeWaypoints.Length < 2)
        {
            return;
        }

        int segCount = routeWaypoints.Length - 1;
        float scaled = Mathf.Clamp01(normT) * segCount;
        int idx = Mathf.Min(Mathf.FloorToInt(scaled), segCount - 1);
        float localT = scaled - idx;
        float smoothT = localT * localT * (3f - 2f * localT);

        Vector3 pos = Vector3.Lerp(routeWaypoints[idx].Position, routeWaypoints[idx + 1].Position, smoothT);
        Vector3 look = Vector3.Lerp(routeWaypoints[idx].LookTarget, routeWaypoints[idx + 1].LookTarget, smoothT);

        cameraRigTransform.position = pos;
        cameraRigTransform.LookAt(look, Vector3.up);
    }

    private void StartRecorders()
    {
        drawCallsRec = TryStartRecorder(ProfilerCategory.Render, "Draw Calls Count");
        setPassRec = TryStartRecorder(ProfilerCategory.Render, "SetPass Calls Count");
        batchesRec = TryStartRecorder(ProfilerCategory.Render, "Batches Count");
        trianglesRec = TryStartRecorder(ProfilerCategory.Render, "Triangles Count");
        gcAllocRec = TryStartRecorder(ProfilerCategory.Memory, "GC Allocated In Frame");
        mainThreadRec = TryStartRecorder(ProfilerCategory.Internal, "Main Thread");
        renderThreadRec = TryStartRecorder(ProfilerCategory.Internal, "Render Thread");
        totalUsedMemRec = TryStartRecorder(ProfilerCategory.Memory, "Total Used Memory");
        textureMemRec = TryStartRecorder(ProfilerCategory.Memory, "Texture Memory");
        audioMemRec = TryStartRecorder(ProfilerCategory.Memory, "Audio Memory");
    }

    private static ProfilerRecorder TryStartRecorder(ProfilerCategory cat, string statName)
    {
        try
        {
            return ProfilerRecorder.StartNew(cat, statName, 1);
        }
        catch
        {
            return default;
        }
    }

    private void DisposeRecorders()
    {
        DisposeSafe(ref drawCallsRec);
        DisposeSafe(ref setPassRec);
        DisposeSafe(ref batchesRec);
        DisposeSafe(ref trianglesRec);
        DisposeSafe(ref gcAllocRec);
        DisposeSafe(ref mainThreadRec);
        DisposeSafe(ref renderThreadRec);
        DisposeSafe(ref totalUsedMemRec);
        DisposeSafe(ref textureMemRec);
        DisposeSafe(ref audioMemRec);
    }

    private static void DisposeSafe(ref ProfilerRecorder rec)
    {
        if (rec.Valid)
        {
            rec.Dispose();
        }
    }

    private static long ReadRecorderLong(ProfilerRecorder rec)
    {
        if (!rec.Valid || rec.Count == 0)
        {
            return -1;
        }

        return rec.LastValue;
    }

    private static double ReadNanosecondsAsMs(ProfilerRecorder rec)
    {
        if (!rec.Valid || rec.Count == 0)
        {
            return -1.0;
        }

        return rec.LastValue * 1e-6;
    }

    private static string FmtDouble(double v) => v >= 0.0 ? v.ToString("F4", Inv) : "N/A";
    private static string FmtLong(long v) => v >= 0 ? v.ToString(Inv) : "N/A";
    private static string BytesToMbString(long bytes) => bytes >= 0 ? (bytes / (1024.0 * 1024.0)).ToString("F2", Inv) : "N/A";

    private static double Percentile(double[] sorted, double p)
    {
        if (sorted == null || sorted.Length == 0) return 0.0;
        double pos = (sorted.Length - 1) * p;
        int lo = (int)Math.Floor(pos);
        int hi = Math.Min(sorted.Length - 1, lo + 1);
        double frac = pos - lo;
        return sorted[lo] * (1.0 - frac) + sorted[hi] * frac;
    }

    private void ParseArguments()
    {
        string[] args = Environment.GetCommandLineArgs();
        string baseOut = Path.Combine(Directory.GetCurrentDirectory(), "BenchResults");

        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            if (a.StartsWith("--run=", StringComparison.OrdinalIgnoreCase) && int.TryParse(a.Substring(6), out int r))
                runIndex = r;
            else if (a.StartsWith("--tag=", StringComparison.OrdinalIgnoreCase))
                tagName = a.Substring(6);
            else if (a.StartsWith("--out=", StringComparison.OrdinalIgnoreCase))
                baseOut = a.Substring(6);
            else if (a.StartsWith("--width=", StringComparison.OrdinalIgnoreCase) && int.TryParse(a.Substring(8), out int w))
                targetWidth = w;
            else if (a.StartsWith("--height=", StringComparison.OrdinalIgnoreCase) && int.TryParse(a.Substring(9), out int h))
                targetHeight = h;
            else if (a.StartsWith("--warmup=", StringComparison.OrdinalIgnoreCase) && int.TryParse(a.Substring(9), out int wu))
                warmupFrames = wu;
            else if (a.StartsWith("--frames=", StringComparison.OrdinalIgnoreCase) && int.TryParse(a.Substring(9), out int fr))
                measuredFrames = fr;
        }

        outputDir = Path.Combine(baseOut, string.Format(Inv, "{0}_run{1}", tagName, runIndex));
    }

    private static bool HasCommandLineFlag(string flag)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
