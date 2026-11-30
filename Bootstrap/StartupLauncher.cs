using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

[assembly: AssemblyVersion("1.0.0.0")]
namespace RMPCS.Startup
{
    // Windows Run entries start this unprivileged launcher. Only the adjacent RMPCS
    // executable and fixed desktop arguments can be launched; Windows performs UAC.
    internal static class StartupLauncher
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length < 1 || args.Length > 2 || args[0] != "--windows-startup" ||
                (args.Length == 2 && args[1] != "--start-in-tray")) return 2;
            try
            {
                string root = AppDomain.CurrentDomain.BaseDirectory;
                string executable = Path.Combine(root, "RMPCS.exe");
                if (!File.Exists(executable)) throw new FileNotFoundException("Keep RMPCS.Startup.exe beside RMPCS.exe.");
                var start = new ProcessStartInfo(executable) {
                    UseShellExecute = true, Verb = "runas", WorkingDirectory = root,
                    Arguments = "--windows-startup" + (args.Length == 2 ? " --start-in-tray" : "")
                };
                using (Process process = Process.Start(start)) { }
                return 0;
            }
            catch (Win32Exception ex) { if (ex.NativeErrorCode == 1223) return 1223; return Failure(ex); }
            catch (Exception ex) { return Failure(ex); }
        }
        private static int Failure(Exception ex)
        {
            MessageBox.Show("Rusty's PC Toolkit could not start as administrator. Open RMPCS.exe to retry.\n\n" + ex.Message,
                "RMPCS startup", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 1;
        }
    }
}
