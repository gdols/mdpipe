using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MdPipe.Infrastructure.Python;

/// <summary>
/// Starts the Python processes MdPipe needs, on a short leash.
/// </summary>
/// <remarks>
/// On Windows they go in a job that ends them when MdPipe ends, however it ends, so a pip cut short
/// can't carry on changing the engine behind the next launch's back. And a Python that can't load,
/// say a python.exe whose python314.dll is missing after an interrupted setup, fails straight away
/// instead of putting up a Windows error box that nobody asked for and MdPipe would sit waiting on.
/// </remarks>
internal static class ChildProcesses
{
    private static readonly Lazy<IntPtr> Job = new(SetUp);

    public static Process Start(ProcessStartInfo psi)
    {
        var job = Job.Value;
        var process = Process.Start(psi) ?? throw new InvalidOperationException($"Failed to start {psi.FileName}.");
        if (job != IntPtr.Zero)
        {
            try { AssignProcessToJobObject(job, process.Handle); }
            catch (InvalidOperationException) { }   // it already finished
        }
        return process;
    }

    /// <summary>Whether a process started here is in the job that ends it with MdPipe.</summary>
    internal static bool EndsWithMdPipe(Process process) =>
        Job.Value != IntPtr.Zero && IsProcessInJob(process.Handle, Job.Value, out var inJob) && inJob;

    private static IntPtr SetUp()
    {
        if (!OperatingSystem.IsWindows()) return IntPtr.Zero;

        // Children inherit this. Without it a missing DLL means a modal box from Windows.
        SetErrorMode(GetErrorMode() | SemFailCriticalErrors | SemNoOpenFileErrorBox);

        var job = CreateJobObject(IntPtr.Zero, null);
        if (job == IntPtr.Zero) return IntPtr.Zero;

        var limits = new JobObjectExtendedLimitInformation
        {
            BasicLimitInformation = new JobObjectBasicLimitInformation { LimitFlags = JobObjectLimitKillOnJobClose }
        };
        var size = Marshal.SizeOf<JobObjectExtendedLimitInformation>();
        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            Marshal.StructureToPtr(limits, buffer, false);
            if (!SetInformationJobObject(job, JobObjectExtendedLimitInformationClass, buffer, (uint)size))
            {
                CloseHandle(job);
                return IntPtr.Zero;
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

        // Never closed on purpose: Windows closes it when MdPipe exits, and that is what ends them.
        return job;
    }

    private const uint SemFailCriticalErrors = 0x0001;
    private const uint SemNoOpenFileErrorBox = 0x8000;
    private const uint JobObjectLimitKillOnJobClose = 0x2000;
    private const int JobObjectExtendedLimitInformationClass = 9;

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectBasicLimitInformation
    {
        public long PerProcessUserTimeLimit;
        public long PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize;
        public UIntPtr MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass;
        public uint SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IoCounters
    {
        public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount;
        public ulong ReadTransferCount, WriteTransferCount, OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JobObjectExtendedLimitInformation
    {
        public JobObjectBasicLimitInformation BasicLimitInformation;
        public IoCounters IoInfo;
        public UIntPtr ProcessMemoryLimit;
        public UIntPtr JobMemoryLimit;
        public UIntPtr PeakProcessMemoryUsed;
        public UIntPtr PeakJobMemoryUsed;
    }

    [DllImport("kernel32.dll")]
    private static extern uint SetErrorMode(uint mode);

    [DllImport("kernel32.dll")]
    private static extern uint GetErrorMode();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateJobObject(IntPtr attributes, string? name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(IntPtr job, int infoClass, IntPtr info, uint length);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool IsProcessInJob(IntPtr process, IntPtr job, out bool result);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);
}
