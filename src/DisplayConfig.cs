using System.Runtime.InteropServices;

namespace DisplayToggleTray;

/// <summary>
/// Minimal CCD (Connecting and Configuring Displays) API interop.
///
/// Design notes (verified against Microsoft Learn documentation and
/// field reports of the Windows 11 24H2 behaviour):
/// - Disabling one display: take the active paths (QDC_ONLY_ACTIVE_PATHS),
///   drop the paths for the target, and re-apply the rest with
///   SDC_USE_SUPPLIED_DISPLAY_CONFIG. The original mode array is passed
///   unchanged so the modeInfoIdx values in the remaining paths stay valid.
/// - Enabling one display: QDC_ALL_PATHS also returns inactive candidate
///   paths, but many of them are combinations that do not physically exist.
///   Each candidate is therefore probed with SDC_VALIDATE first, and only a
///   candidate that validates is applied. If no candidate validates, the
///   code falls back to SDC_TOPOLOGY_EXTEND, which restores the last saved
///   extended-desktop topology from the Windows persistence database.
/// - A topology combination Windows has never seen can fail with
///   ERROR_GEN_FAILURE (31). Saving an applied configuration with
///   SDC_SAVE_TO_DATABASE seeds that database so later toggles succeed.
/// </summary>
internal static class DisplayConfig
{
    // ---- QueryDisplayConfig flags ----
    private const uint QDC_ALL_PATHS = 0x00000001;
    private const uint QDC_ONLY_ACTIVE_PATHS = 0x00000002;

    // ---- SetDisplayConfig flags ----
    private const uint SDC_TOPOLOGY_EXTEND = 0x00000004;
    private const uint SDC_USE_SUPPLIED_DISPLAY_CONFIG = 0x00000020;
    private const uint SDC_VALIDATE = 0x00000040;
    private const uint SDC_APPLY = 0x00000080;
    private const uint SDC_SAVE_TO_DATABASE = 0x00000200;
    private const uint SDC_ALLOW_CHANGES = 0x00000400;

    private const uint DISPLAYCONFIG_PATH_ACTIVE = 0x00000001;
    private const int ERROR_SUCCESS = 0;

    // ---- Structs ----

    [StructLayout(LayoutKind.Sequential)]
    internal struct Luid
    {
        public uint LowPart;
        public int HighPart;

        public bool Equals(Luid other) => LowPart == other.LowPart && HighPart == other.HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rational
    {
        public uint Numerator;
        public uint Denominator;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PointL
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PathSourceInfo
    {
        public Luid AdapterId;
        public uint Id;
        public uint ModeInfoIdx;
        public uint StatusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PathTargetInfo
    {
        public Luid AdapterId;
        public uint Id;
        public uint ModeInfoIdx;
        public int OutputTechnology;
        public int Rotation;
        public int Scaling;
        public Rational RefreshRate;
        public int ScanLineOrdering;
        [MarshalAs(UnmanagedType.Bool)]
        public bool TargetAvailable;
        public uint StatusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PathInfo
    {
        public PathSourceInfo SourceInfo;
        public PathTargetInfo TargetInfo;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct VideoSignalInfo
    {
        public ulong PixelRate;
        public Rational HSyncFreq;
        public Rational VSyncFreq;
        public uint ActiveCx;   // DISPLAYCONFIG_2DREGION.totalSize
        public uint ActiveCy;
        public uint TotalCx;
        public uint TotalCy;
        public uint VideoStandard;
        public uint ScanLineOrdering;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TargetMode
    {
        public VideoSignalInfo TargetVideoSignalInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SourceMode
    {
        public uint Width;
        public uint Height;
        public int PixelFormat;
        public PointL Position;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DesktopImageInfo
    {
        public PointL PathSourceSize;
        public uint RectLeft;   // DISPLAYCONFIG_RECT (4 x int32)
        public uint RectTop;
        public uint RectRight;
        public uint RectBottom;
        public PointL DesktopImageRegion;
        public PointL DesktopImageClip;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct ModeInfoUnion
    {
        [FieldOffset(0)] public TargetMode TargetMode;
        [FieldOffset(0)] public SourceMode SourceMode;
        [FieldOffset(0)] public DesktopImageInfo DesktopImageInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ModeInfo
    {
        public int InfoType;
        public uint Id;
        public Luid AdapterId;
        public ModeInfoUnion Union;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DeviceInfoHeader
    {
        public int Type;
        public uint Size;
        public Luid AdapterId;
        public uint Id;
    }

    private const int DisplayConfigDeviceInfoGetTargetName = 2;
    private const int DisplayConfigDeviceInfoGetSourceName = 1;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct TargetDeviceName
    {
        public DeviceInfoHeader Header;
        public uint Flags;
        public int OutputTechnology;
        public ushort EdidManufactureId;
        public ushort EdidProductCodeId;
        public uint ConnectorInstance;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string MonitorFriendlyDeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string MonitorDevicePath;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SourceDeviceName
    {
        public DeviceInfoHeader Header;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string ViewGdiDeviceName;
    }

    // ---- P/Invoke ----

    [DllImport("user32.dll")]
    private static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);

    [DllImport("user32.dll")]
    private static extern int QueryDisplayConfig(uint flags, ref uint numPathArrayElements, [Out] PathInfo[] pathInfoArray, ref uint numModeInfoArrayElements, [Out] ModeInfo[] modeInfoArray, IntPtr currentTopologyId);

    [DllImport("user32.dll")]
    private static extern int SetDisplayConfig(uint numPathArrayElements, [In] PathInfo[] pathInfoArray, uint numModeInfoArrayElements, [In] ModeInfo[] modeInfoArray, uint flags);

    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(ref TargetDeviceName requestPacket);

    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(ref SourceDeviceName requestPacket);

    // ---- Public model ----

    internal sealed class DisplayTarget
    {
        public required string Key { get; init; }          // adapter + target id
        public required string FriendlyName { get; init; } // the monitor's EDID friendly name
        public required bool IsActive { get; init; }
        internal Luid AdapterId { get; init; }
        internal uint TargetId { get; init; }
    }

    private static (PathInfo[] Paths, ModeInfo[] Modes) Query(uint flags)
    {
        int result = GetDisplayConfigBufferSizes(flags, out uint pathCount, out uint modeCount);
        if (result != ERROR_SUCCESS)
            throw new InvalidOperationException($"GetDisplayConfigBufferSizes failed: {result}");

        // Buffer sizes can grow between the two calls; retry a few times.
        for (int attempt = 0; attempt < 4; attempt++)
        {
            var paths = new PathInfo[pathCount];
            var modes = new ModeInfo[modeCount];
            uint p = pathCount, m = modeCount;
            result = QueryDisplayConfig(flags, ref p, paths, ref m, modes, IntPtr.Zero);
            if (result == ERROR_SUCCESS)
            {
                Array.Resize(ref paths, (int)p);
                Array.Resize(ref modes, (int)m);
                return (paths, modes);
            }
            // ERROR_INSUFFICIENT_BUFFER = 122: enlarge and retry.
            if (result != 122) break;
            pathCount *= 2;
            modeCount *= 2;
        }
        throw new InvalidOperationException($"QueryDisplayConfig failed: {result}");
    }

    private static string GetFriendlyName(Luid adapterId, uint targetId)
    {
        var name = new TargetDeviceName
        {
            Header = new DeviceInfoHeader
            {
                Type = DisplayConfigDeviceInfoGetTargetName,
                Size = (uint)Marshal.SizeOf<TargetDeviceName>(),
                AdapterId = adapterId,
                Id = targetId,
            },
            MonitorFriendlyDeviceName = string.Empty,
            MonitorDevicePath = string.Empty,
        };
        int result = DisplayConfigGetDeviceInfo(ref name);
        if (result == ERROR_SUCCESS && !string.IsNullOrWhiteSpace(name.MonitorFriendlyDeviceName))
            return name.MonitorFriendlyDeviceName.Trim();
        return $"Display {targetId}";
    }

    /// <summary>Lists every physically available display target once.</summary>
    internal static IReadOnlyList<DisplayTarget> ListTargets()
    {
        var (allPaths, _) = Query(QDC_ALL_PATHS);
        var (activePaths, _) = Query(QDC_ONLY_ACTIVE_PATHS);

        var activeKeys = new HashSet<string>(
            activePaths.Select(p => KeyOf(p.TargetInfo.AdapterId, p.TargetInfo.Id)));

        var targets = new List<DisplayTarget>();
        var seen = new HashSet<string>();
        foreach (var path in allPaths)
        {
            if (!path.TargetInfo.TargetAvailable) continue;
            string key = KeyOf(path.TargetInfo.AdapterId, path.TargetInfo.Id);
            if (!seen.Add(key)) continue;
            targets.Add(new DisplayTarget
            {
                Key = key,
                FriendlyName = GetFriendlyName(path.TargetInfo.AdapterId, path.TargetInfo.Id),
                IsActive = activeKeys.Contains(key),
                AdapterId = path.TargetInfo.AdapterId,
                TargetId = path.TargetInfo.Id,
            });
        }
        return targets;
    }

    private static string KeyOf(Luid adapterId, uint targetId)
        => $"{adapterId.HighPart}:{adapterId.LowPart}:{targetId}";

    private static bool SameTarget(PathInfo path, DisplayTarget target)
        => path.TargetInfo.Id == target.TargetId && path.TargetInfo.AdapterId.Equals(target.AdapterId);

    /// <summary>Disables one display. Refuses to disable the last active one.</summary>
    internal static void Disable(DisplayTarget target)
    {
        var (paths, modes) = Query(QDC_ONLY_ACTIVE_PATHS);
        var kept = paths.Where(p => !SameTarget(p, target)).ToArray();
        if (kept.Length == paths.Length) return; // already off
        if (kept.Length == 0)
            throw new InvalidOperationException("Cannot disable the last active display.");

        int result = SetDisplayConfig(
            (uint)kept.Length, kept,
            (uint)modes.Length, modes,
            SDC_APPLY | SDC_USE_SUPPLIED_DISPLAY_CONFIG | SDC_ALLOW_CHANGES | SDC_SAVE_TO_DATABASE);
        if (result != ERROR_SUCCESS)
            throw new InvalidOperationException($"SetDisplayConfig (disable) failed: {result}");
    }

    /// <summary>
    /// Enables one display. Tries each candidate path from QDC_ALL_PATHS with
    /// SDC_VALIDATE, applies the first one that validates, and falls back to
    /// SDC_TOPOLOGY_EXTEND when no candidate validates.
    /// </summary>
    internal static void Enable(DisplayTarget target)
    {
        var (activePaths, activeModes) = Query(QDC_ONLY_ACTIVE_PATHS);
        if (activePaths.Any(p => SameTarget(p, target))) return; // already on

        var (allPaths, allModes) = Query(QDC_ALL_PATHS);

        // Distinct candidate sources for this target.
        var candidates = allPaths
            .Where(p => SameTarget(p, target) && p.TargetInfo.TargetAvailable)
            .GroupBy(p => $"{p.SourceInfo.AdapterId.HighPart}:{p.SourceInfo.AdapterId.LowPart}:{p.SourceInfo.Id}")
            .Select(g => g.First())
            .ToList();

        foreach (var candidate in candidates)
        {
            var trial = new List<PathInfo>(activePaths);
            var cand = candidate;
            cand.Flags |= DISPLAYCONFIG_PATH_ACTIVE;
            trial.Add(cand);

            // Use the mode array from QDC_ALL_PATHS for the trial: it is the
            // only array that can contain the candidate's mode entries.
            int validate = SetDisplayConfig(
                (uint)trial.Count, trial.ToArray(),
                (uint)allModes.Length, allModes,
                SDC_VALIDATE | SDC_USE_SUPPLIED_DISPLAY_CONFIG | SDC_ALLOW_CHANGES);
            if (validate != ERROR_SUCCESS) continue;

            int apply = SetDisplayConfig(
                (uint)trial.Count, trial.ToArray(),
                (uint)allModes.Length, allModes,
                SDC_APPLY | SDC_USE_SUPPLIED_DISPLAY_CONFIG | SDC_ALLOW_CHANGES | SDC_SAVE_TO_DATABASE);
            if (apply == ERROR_SUCCESS) return;
        }

        // Fallback: restore the last saved extended topology. This turns the
        // display back on with its previously saved position and mode.
        int fallback = SetDisplayConfig(0, Array.Empty<PathInfo>(), 0, Array.Empty<ModeInfo>(), SDC_APPLY | SDC_TOPOLOGY_EXTEND);
        if (fallback != ERROR_SUCCESS)
            throw new InvalidOperationException($"SetDisplayConfig (enable fallback) failed: {fallback}");
    }

    /// <summary>Restores the last saved extended-desktop topology (all displays on).</summary>
    internal static void EnableAll()
    {
        int result = SetDisplayConfig(0, Array.Empty<PathInfo>(), 0, Array.Empty<ModeInfo>(), SDC_APPLY | SDC_TOPOLOGY_EXTEND);
        if (result != ERROR_SUCCESS)
            throw new InvalidOperationException($"SetDisplayConfig (extend) failed: {result}");
    }
}
