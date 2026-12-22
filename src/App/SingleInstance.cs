using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using BarMonitor.Interop;

namespace BarMonitor.App
{
    /// <summary>
    /// One tray instance per session. The first start owns a named mutex; later starts hand their
    /// command to it over WM_COPYDATA (see MessageWindow) and exit.
    /// </summary>
    public sealed class SingleInstance : IDisposable
    {
        /// <summary>WM_COPYDATA dwData tag of our commands: "BRM1".</summary>
        public const int CommandMagic = 0x42524D31;

        /// <summary>Longest command Forward sends, in characters.</summary>
        public const int MaxCommandChars = 256;

        private const int FindTimeoutMs = 2000;
        private const int FindPollMs = 100;
        private const uint SendTimeoutMs = 3000;

        // The mutex lives in a field of this object, which the caller keeps in a static field:
        // a mutex referenced only by a local can be collected (and released) in Release builds.
        private Mutex mutex;
        private bool owned;
        private readonly bool isFirst;
        private readonly int ownerThreadId;

        private SingleInstance(Mutex mutex, bool owned)
        {
            this.mutex = mutex;
            this.owned = owned;
            isFirst = owned;
            ownerThreadId = Thread.CurrentThread.ManagedThreadId;
        }

        /// <summary>Takes the named mutex. IsFirst = false means another instance owns it.</summary>
        public static SingleInstance Acquire()
        {
            return AcquireNamed(AppConstants.InstanceMutexName);
        }

        /// <summary>True when this process owns the instance mutex.</summary>
        public bool IsFirst
        {
            get { return isFirst; }
        }

        /// <summary>Sends a text command to the running instance. Returns 0 on success, 3 when it does not answer.</summary>
        public static int Forward(string command)
        {
            return ForwardTo(AppConstants.IpcWindowTitle, command, FindTimeoutMs);
        }

        /// <summary>The command as UTF-16 with a terminating zero, or null when it cannot be sent.</summary>
        public static byte[] EncodeCommand(string command)
        {
            if (command == null || command.Length > MaxCommandChars || command.IndexOf('\0') >= 0) return null;
            return Encoding.Unicode.GetBytes(command + "\0");
        }

        /// <summary>Releases the mutex if owned. Call it on the thread that called Acquire.</summary>
        public void Dispose()
        {
            Mutex m = mutex;
            mutex = null;
            if (m == null) return;
            if (owned)
            {
                owned = false;
                // Ownership belongs to the acquiring thread; from any other thread ReleaseMutex
                // would throw (or release a different owner), so only the handle is closed then.
                if (Thread.CurrentThread.ManagedThreadId == ownerThreadId)
                {
                    try
                    {
                        m.ReleaseMutex();
                    }
                    catch (Exception ex)
                    {
                        Log.Warn("ReleaseMutex failed: " + ex.Message);
                    }
                }
                else
                {
                    Log.Warn("SingleInstance disposed off its thread; the mutex is freed at exit");
                }
            }
            try
            {
                m.Dispose();
            }
            catch (Exception ex)
            {
                Log.Warn("Closing the instance mutex failed: " + ex.Message);
            }
        }

        internal static SingleInstance AcquireNamed(string name)
        {
            Mutex m = null;
            bool owned = false;
            try
            {
                m = new Mutex(false, name);
                try
                {
                    owned = m.WaitOne(0, false);
                }
                catch (AbandonedMutexException)
                {
                    // The previous owner died without releasing: the wait still succeeded.
                    owned = true;
                    Log.Warn("Instance mutex was abandoned by a previous instance; taking it");
                }
            }
            catch (Exception ex)
            {
                // Not first is the safe answer: two instances would draw two widgets.
                Log.Error("Could not take the instance mutex " + name, ex);
                if (m != null)
                {
                    m.Dispose();
                    m = null;
                }
                owned = false;
            }
            if (m != null && !owned)
            {
                m.Dispose();
                m = null;
            }
            return new SingleInstance(m, owned);
        }

        /// <summary>Forward with an explicit window title and lookup timeout (tests use a private title).</summary>
        internal static int ForwardTo(string title, string command, int findTimeoutMs)
        {
            try
            {
                if (EncodeCommand(command) == null)
                {
                    Log.Warn("Forward: command rejected (null, too long or contains a zero)");
                    return 3;
                }
                IntPtr hwnd = FindWithRetry(title, findTimeoutMs);
                if (hwnd == IntPtr.Zero)
                {
                    Log.Warn("Forward: no window titled " + title);
                    return 3;
                }
                uint pid;
                NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
                if (pid != 0)
                {
                    // Lets the first instance bring its popup to the front for "show".
                    NativeMethods.AllowSetForegroundWindow((int)pid);
                }
                if (!SendCommand(hwnd, command)) return 3;
                Log.Info("Forwarded command: " + command);
                return 0;
            }
            catch (Exception ex)
            {
                Log.Error("Forward failed", ex);
                return 3;
            }
        }

        /// <summary>Sends one command with WM_COPYDATA. True when the window accepted it.</summary>
        internal static bool SendCommand(IntPtr hwnd, string command)
        {
            byte[] payload = EncodeCommand(command);
            if (payload == null || hwnd == IntPtr.Zero) return false;
            IntPtr buffer = IntPtr.Zero;
            try
            {
                // StringToHGlobalUni writes the same bytes as EncodeCommand, terminator included.
                buffer = Marshal.StringToHGlobalUni(command);
                NativeMethods.COPYDATASTRUCT cds = new NativeMethods.COPYDATASTRUCT();
                cds.dwData = new IntPtr(CommandMagic);
                cds.cbData = payload.Length;
                cds.lpData = buffer;
                IntPtr result;
                IntPtr sent = NativeMethods.SendMessageTimeout(hwnd, NativeMethods.WM_COPYDATA, IntPtr.Zero,
                    ref cds, NativeMethods.SMTO_ABORTIFHUNG, SendTimeoutMs, out result);
                if (sent == IntPtr.Zero)
                {
                    Log.Warn("Forward: the running instance did not answer (error "
                        + Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture) + ")");
                    return false;
                }
                if (result == IntPtr.Zero)
                {
                    Log.Warn("Forward: the running instance rejected the command");
                    return false;
                }
                return true;
            }
            finally
            {
                if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer);
            }
        }

        private static IntPtr FindWithRetry(string title, int timeoutMs)
        {
            // The first instance may own the mutex but not have created its window yet.
            long deadline = Clock.NowMs + Math.Max(0, timeoutMs);
            while (true)
            {
                IntPtr hwnd = NativeMethods.FindWindow(null, title);
                if (hwnd != IntPtr.Zero) return hwnd;
                if (Clock.NowMs >= deadline) return IntPtr.Zero;
                Thread.Sleep(FindPollMs);
            }
        }
    }
}
