using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: System.Reflection.AssemblyTitle("Suat")]
[assembly: System.Reflection.AssemblyVersion("2.0.0.0")]

namespace Suat
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            string root = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
#if DEV
            string Arg(string n) { int i = Array.IndexOf(args, n); return i >= 0 ? args[i + 1] : null; }
            root = Arg("--root") ?? root;
#endif
            using (var one = new Mutex(true, "Suat-" + root.ToLowerInvariant().Replace('\\', '/'), out bool first))
            {
                Application.EnableVisualStyles();
                if (!first) { MessageBox.Show("Suat is already open.", "Suat"); return; }
                try
                {
                    var form = new MainForm(new Api(root));
#if DEV
                    form.TestScript = Arg("--test"); form.TestOut = Arg("--out");
#endif
                    Application.Run(form);
                }
                catch (Exception e) { MessageBox.Show(e.Message, "Suat could not start", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }
    }
}
