#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class OptimizationRuntimeProbe
{
    private static OptimizationRuntimeProbeRunner runner;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        if (runner != null)
            return;

        GameObject probeObject = new GameObject("OptimizationRuntimeProbe");
        UnityEngine.Object.DontDestroyOnLoad(probeObject);
        runner = probeObject.AddComponent<OptimizationRuntimeProbeRunner>();
    }

    public static void BeginScenario(string scenarioName)
    {
        if (runner != null)
            runner.BeginScenario(scenarioName);
    }
}

public sealed class OptimizationRuntimeProbeRunner : MonoBehaviour
{
    private const int WarmupFrameCount = 120;
    private const int MeasurementFrameCount = 600;
    private const string OutputFileName = "optimization-runtime.json";

    private readonly List<long> mainThreadSamples = new List<long>(MeasurementFrameCount);
    private readonly List<long> gcAllocatedSamples = new List<long>(MeasurementFrameCount);
    private readonly List<double> frameTimeSamples = new List<double>(MeasurementFrameCount);
    private readonly List<double> cpuFrameTimeSamples = new List<double>(MeasurementFrameCount);
    private readonly List<double> gpuFrameTimeSamples = new List<double>(MeasurementFrameCount);
    private readonly FrameTiming[] frameTimings = new FrameTiming[1];
    private readonly OptimizationDeviceProfileData profileData = new OptimizationDeviceProfileData();

    private ProfilerRecorder mainThreadRecorder;
    private ProfilerRecorder gcAllocatedRecorder;
    private ProfilerRecorder totalUsedMemoryRecorder;
    private ProfilerRecorder totalReservedMemoryRecorder;
    private int warmupFrames;
    private string activeScenario;
    private double scenarioStartedAt;

    private void Awake()
    {
        profileData.deviceModel = SystemInfo.deviceModel;
        profileData.operatingSystem = SystemInfo.operatingSystem;
        profileData.graphicsDeviceName = SystemInfo.graphicsDeviceName;
        profileData.systemMemoryMb = SystemInfo.systemMemorySize;
        profileData.startupRealtimeSeconds = Time.realtimeSinceStartupAsDouble;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        StopRecorders();
    }

    private void Update()
    {
        if (string.IsNullOrEmpty(activeScenario))
            return;

        if (warmupFrames < WarmupFrameCount)
        {
            warmupFrames++;
            return;
        }

        FrameTimingManager.CaptureFrameTimings();
        AddRecorderValue(mainThreadRecorder, mainThreadSamples);
        AddRecorderValue(gcAllocatedRecorder, gcAllocatedSamples);
        frameTimeSamples.Add(Time.unscaledDeltaTime * 1000d);

        uint timingCount = FrameTimingManager.GetLatestTimings(1, frameTimings);
        if (timingCount > 0)
        {
            cpuFrameTimeSamples.Add(frameTimings[0].cpuFrameTime);
            gpuFrameTimeSamples.Add(frameTimings[0].gpuFrameTime);
        }

        if (frameTimeSamples.Count >= MeasurementFrameCount)
            CompleteScenario();
    }

    public void BeginScenario(string scenarioName)
    {
        StopRecorders();
        StartRecorders();
        activeScenario = string.IsNullOrWhiteSpace(scenarioName) ? "Unnamed" : scenarioName;
        scenarioStartedAt = Time.realtimeSinceStartupAsDouble;
        warmupFrames = 0;
        mainThreadSamples.Clear();
        gcAllocatedSamples.Clear();
        frameTimeSamples.Clear();
        cpuFrameTimeSamples.Clear();
        gpuFrameTimeSamples.Clear();
        Debug.Log($"[OptimizationRuntimeProbe] Scenario started: {activeScenario}");
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode loadSceneMode)
    {
        BeginScenario(scene.name);
    }

    private void CompleteScenario()
    {
        OptimizationDeviceScenarioData scenarioData = new OptimizationDeviceScenarioData();
        scenarioData.name = activeScenario;
        scenarioData.startedAtSeconds = scenarioStartedAt;
        scenarioData.completedAtSeconds = Time.realtimeSinceStartupAsDouble;
        scenarioData.frameSampleCount = frameTimeSamples.Count;
        scenarioData.frameAverageMs = Average(frameTimeSamples);
        scenarioData.frameP95Ms = Percentile(frameTimeSamples, 0.95d);
        scenarioData.frameP99Ms = Percentile(frameTimeSamples, 0.99d);
        scenarioData.mainThreadAverageMs = AverageNanosecondsMilliseconds(mainThreadSamples);
        scenarioData.mainThreadP95Ms = PercentileNanosecondsMilliseconds(mainThreadSamples, 0.95d);
        scenarioData.gcAllocatedAverageBytes = AverageLong(gcAllocatedSamples);
        scenarioData.gcAllocatedPeakBytes = Maximum(gcAllocatedSamples);
        scenarioData.cpuFrameAverageMs = Average(cpuFrameTimeSamples);
        scenarioData.gpuFrameAverageMs = Average(gpuFrameTimeSamples);
        scenarioData.totalUsedMemoryBytes = totalUsedMemoryRecorder.Valid ? totalUsedMemoryRecorder.LastValue : 0L;
        scenarioData.totalReservedMemoryBytes = totalReservedMemoryRecorder.Valid ? totalReservedMemoryRecorder.LastValue : 0L;
        profileData.scenarios.Add(scenarioData);
        WriteProfile();

        Debug.Log($"[OptimizationRuntimeProbe] Scenario completed: {activeScenario}, "
            + $"frame={scenarioData.frameAverageMs:F3}ms, main={scenarioData.mainThreadAverageMs:F3}ms, "
            + $"gpu={scenarioData.gpuFrameAverageMs:F3}ms, gc={scenarioData.gcAllocatedAverageBytes}B");
        activeScenario = string.Empty;
        StopRecorders();
    }

    private void StartRecorders()
    {
        mainThreadRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", MeasurementFrameCount);
        gcAllocatedRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", MeasurementFrameCount);
        totalUsedMemoryRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
        totalReservedMemoryRecorder = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Reserved Memory");
    }

    private void StopRecorders()
    {
        DisposeRecorder(ref mainThreadRecorder);
        DisposeRecorder(ref gcAllocatedRecorder);
        DisposeRecorder(ref totalUsedMemoryRecorder);
        DisposeRecorder(ref totalReservedMemoryRecorder);
    }

    private void WriteProfile()
    {
        profileData.measuredAtUtc = DateTime.UtcNow.ToString("O");
        string outputPath = Path.Combine(Application.persistentDataPath, OutputFileName);
        File.WriteAllText(outputPath, JsonUtility.ToJson(profileData, true));
    }

    private static void AddRecorderValue(ProfilerRecorder recorder, List<long> samples)
    {
        if (recorder.Valid)
            samples.Add(recorder.LastValue);
    }

    private static double Average(List<double> samples)
    {
        if (samples == null || samples.Count == 0)
            return 0d;

        double total = 0d;
        for (int sampleIndex = 0; sampleIndex < samples.Count; sampleIndex++)
            total += samples[sampleIndex];

        return total / samples.Count;
    }

    private static double Percentile(List<double> samples, double percentile)
    {
        if (samples == null || samples.Count == 0)
            return 0d;

        double[] sortedSamples = samples.ToArray();
        Array.Sort(sortedSamples);
        int percentileIndex = (int)Math.Ceiling(percentile * sortedSamples.Length) - 1;
        percentileIndex = Math.Max(0, Math.Min(percentileIndex, sortedSamples.Length - 1));
        return sortedSamples[percentileIndex];
    }

    private static double AverageNanosecondsMilliseconds(List<long> samples)
    {
        if (samples == null || samples.Count == 0)
            return 0d;

        double totalNanoseconds = 0d;
        for (int sampleIndex = 0; sampleIndex < samples.Count; sampleIndex++)
            totalNanoseconds += samples[sampleIndex];

        return totalNanoseconds / samples.Count / 1000000d;
    }

    private static double PercentileNanosecondsMilliseconds(List<long> samples, double percentile)
    {
        if (samples == null || samples.Count == 0)
            return 0d;

        long[] sortedSamples = samples.ToArray();
        Array.Sort(sortedSamples);
        int percentileIndex = (int)Math.Ceiling(percentile * sortedSamples.Length) - 1;
        percentileIndex = Math.Max(0, Math.Min(percentileIndex, sortedSamples.Length - 1));
        return sortedSamples[percentileIndex] / 1000000d;
    }

    private static long AverageLong(List<long> samples)
    {
        if (samples == null || samples.Count == 0)
            return 0L;

        decimal total = 0m;
        for (int sampleIndex = 0; sampleIndex < samples.Count; sampleIndex++)
            total += samples[sampleIndex];

        return (long)(total / samples.Count);
    }

    private static long Maximum(List<long> samples)
    {
        if (samples == null || samples.Count == 0)
            return 0L;

        long maximum = samples[0];
        for (int sampleIndex = 1; sampleIndex < samples.Count; sampleIndex++)
        {
            if (samples[sampleIndex] > maximum)
                maximum = samples[sampleIndex];
        }

        return maximum;
    }

    private static void DisposeRecorder(ref ProfilerRecorder recorder)
    {
        if (recorder.Valid)
            recorder.Dispose();

        recorder = default;
    }
}

[Serializable]
public sealed class OptimizationDeviceProfileData
{
    public string measuredAtUtc;
    public string deviceModel;
    public string operatingSystem;
    public string graphicsDeviceName;
    public int systemMemoryMb;
    public double startupRealtimeSeconds;
    public List<OptimizationDeviceScenarioData> scenarios = new List<OptimizationDeviceScenarioData>();
}

[Serializable]
public sealed class OptimizationDeviceScenarioData
{
    public string name;
    public double startedAtSeconds;
    public double completedAtSeconds;
    public int frameSampleCount;
    public double frameAverageMs;
    public double frameP95Ms;
    public double frameP99Ms;
    public double mainThreadAverageMs;
    public double mainThreadP95Ms;
    public long gcAllocatedAverageBytes;
    public long gcAllocatedPeakBytes;
    public double cpuFrameAverageMs;
    public double gpuFrameAverageMs;
    public long totalUsedMemoryBytes;
    public long totalReservedMemoryBytes;
}
#endif
