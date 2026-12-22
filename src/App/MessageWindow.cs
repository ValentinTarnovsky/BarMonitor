using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using BarMonitor.Interop;

namespace BarMonitor.App
{
    /// <summary>
    /// Hidden window that receives forwarded commands (WM_COPYDATA). It is a never-shown TOP-LEVEL
    /// window, not a message-only one, because FindWindow cannot see those. Lives on the UI thread.
    /// </summary>
    public sealed class MessageWindow : NativeWindow, IDisposable
    {
        /// <summary>Smallest accepted payload: just the terminating zero.</summary>
        public const int MinPayloadBytes = 2;

        /// <summary>Largest accepted payload in bytes (512 UTF-16 chars plus the terminator).</summary>
        public const int MaxPayloadBytes = 1026;

        private const int WM_CLOSE = 0x0010;

        private bool disposed;

        /// <summary>IPC text from another instance, raised on the UI thread after the sender was answered.</summary>
        public event Action<string> CommandReceived;

        /// <param name="title">Caption the forwarder looks for (tests use a private one).</param>
        public MessageWindow(string title)
        {
            CreateParams cp = new CreateParams();
            cp.Caption = title;
            cp.Style = 0; // no WS_VISIBLE: never shown, so never in Alt-Tab or the taskbar
            CreateHandle(cp);

            // Lets a forwarder at another integrity level reach us; harmless at the same level.
            if (!NativeMethods.ChangeWindowMessageFilterEx(Handle, (uint)NativeMethods.WM_COPYDATA,
                NativeMethods.MSGFLT_ALLOW, IntPtr.Zero))
            {
                Log.Warn("ChangeWindowMessageFilterEx failed, error "
                    + Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture));
            }
        }

        /// <summary>True when dwData and the byte count describe one of our commands.</summary>
        public static bool IsValidHeader(IntPtr dwData, int cbData)
        {
            return dwData.ToInt64() == SingleInstance.CommandMagic
                && cbData >= MinPayloadBytes && cbData <= MaxPayloadBytes && cbData % 2 == 0;
        }

        /// <summary>Validates and decodes a WM_COPYDATA payload. Trailing zeros are trimmed.</summary>
        public static bool TryDecode(IntPtr dwData, byte[] bytes, out string command)
        {
            command = null;
            if (bytes == null || !IsValidHeader(dwData, bytes.Length)) return false;
            command = Encoding.Unicode.GetString(bytes).TrimEnd('\0');
            return true;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (Handle != IntPtr.Zero) DestroyHandle();
        }

        protected override void WndProc(ref Message m)
        {
            try
            {
                if (m.Msg == NativeMethods.WM_COPYDATA)
                {
                    if (HandleCopyData(m.LParam))
                    {
                        m.Result = (IntPtr)1;
                        return;
                    }
                }
                else if (m.Msg == WM_CLOSE)
                {
                    // DefWindowProc would destroy the window and silently break IPC
                    // (taskkill without /F sends WM_CLOSE to every top-level window).
                    Log.Info("Ignoring WM_CLOSE on the IPC window");
                    m.Result = IntPtr.Zero;
                    return;
                }
                base.WndProc(ref m);
            }
            catch (Exception ex)
            {
                Log.Error("MessageWindow.WndProc failed for message 0x"
                    + m.Msg.ToString("X4", CultureInfo.InvariantCulture), ex);
            }
        }

        private bool HandleCopyData(IntPtr lParam)
        {
            if (lParam == IntPtr.Zero) return false;
            NativeMethods.COPYDATASTRUCT cds = (NativeMethods.COPYDATASTRUCT)Marshal.PtrToStructure(
                lParam, typeof(NativeMethods.COPYDATASTRUCT));
            if (!IsValidHeader(cds.dwData, cds.cbData) || cds.lpData == IntPtr.Zero)
            {
                Log.Warn("Ignoring a WM_COPYDATA that is not ours");
                return false;
            }
            // Copy now: lpData is only valid until WndProc returns.
            byte[] bytes = new byte[cds.cbData];
            Marshal.Copy(cds.lpData, bytes, 0, bytes.Length);
            string command;
            if (!TryDecode(cds.dwData, bytes, out command)) return false;

            // The sender is blocked in SendMessageTimeout until we return, and "exit" must not
            // tear this window down while we are still inside WndProc: defer when we can.
            WindowsFormsSynchronizationContext context = SynchronizationContext.Current as WindowsFormsSynchronizationContext;
            if (context != null) context.Post(RaiseCommand, command);
            else RaiseCommand(command);
            return true;
        }

        private void RaiseCommand(object state)
        {
            try
            {
                if (disposed) return;
                Action<string> handler = CommandReceived;
                if (handler != null) handler((string)state);
            }
            catch (Exception ex)
            {
                Log.Error("CommandReceived handler failed", ex);
            }
        }
    }
}
