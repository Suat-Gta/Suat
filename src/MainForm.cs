using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Suat
{
    /// The window: one web view showing ui\, which talks to Api through JSON messages.
    public sealed class MainForm : Form
    {
        const string Host = "suat.app";
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);

        readonly Api api;
        readonly WebView2 view = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(23, 25, 26) };
        readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 200 };
#if DEV
        public string TestScript, TestOut;
#endif
        public MainForm(Api api)
        {
            this.api = api;
            Text = "Suat";
            BackColor = Color.FromArgb(23, 25, 26);
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1240, 800);
            MinimumSize = new Size(900, 620);
            StartPosition = FormStartPosition.CenterScreen;
            Controls.Add(view);
            api.Event = (name, data) => Post(new Dictionary<string, object> { ["event"] = name, ["data"] = data });
            api.Window = this;
            Load += async (s, e) => { try { await Start(); } catch (Exception x) { MessageBox.Show(this, "Suat needs the Microsoft Edge WebView2 Runtime, which is part of Windows 11.\n\n" + x.Message, "Suat"); Close(); } };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int on = 1; DwmSetWindowAttribute(Handle, 20, ref on, 4);
        }

        async Task Start()
        {
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(api.Root, "webview"));
            await view.EnsureCoreWebView2Async(env);
            var core = view.CoreWebView2;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.IsGeneralAutofillEnabled = false;
            core.SetVirtualHostNameToFolderMapping(Host, Path.Combine(Application.StartupPath, "ui"), CoreWebView2HostResourceAccessKind.DenyCors);
            // Only Suat's own pages: nothing is loaded from or sent to the internet.
            core.NavigationStarting += (s, e) => { if (!Own(e.Uri)) e.Cancel = true; };
            core.FrameNavigationStarting += (s, e) => { if (!Own(e.Uri)) e.Cancel = true; };
            core.NewWindowRequested += (s, e) => e.Handled = true;
            core.WebMessageReceived += (s, e) => { if (Own(e.Source)) Handle_(e.WebMessageAsJson); };
#if DEV
            core.NavigationCompleted += async (s, e) => { if (TestScript != null) await RunTest(); };
#endif
            core.Navigate("https://" + Host + "/index.html");
        }

        static bool Own(string uri) => Uri.TryCreate(uri, UriKind.Absolute, out var u) && (u.Host == Host && u.Scheme == "https" || uri == "about:blank");

        void Handle_(string text)
        {
            var m = (Dictionary<string, object>)json.DeserializeObject(text);
            var args = m.TryGetValue("args", out var a) ? a as Dictionary<string, object> : null;
            void Reply(object result, string error) => Post(new Dictionary<string, object> { ["id"] = m["id"], ["result"] = result, ["error"] = error });
            var method = (string)m["method"];
            if (Api.NeedsWindow(method)) { try { Reply(api.Call(method, args), null); } catch (Exception x) { Reply(null, x.Message); } return; }
            Task.Run(() => { try { Reply(api.Call(method, args), null); } catch (Exception x) { Reply(null, (x.InnerException ?? x).Message); } });
        }

        void Post(object message)
        {
            if (IsDisposed || !IsHandleCreated) return;
            var text = json.Serialize(message);
            try { BeginInvoke((Action)(() => view.CoreWebView2?.PostWebMessageAsJson(text))); } catch (InvalidOperationException) { }
        }

#if DEV
        async Task RunTest()
        {
            var script = File.ReadAllText(TestScript); TestScript = null;
            await view.CoreWebView2.ExecuteScriptAsync("window.__t=null;(async()=>{try{window.__t={ok:await(async()=>{" + script + "})()}}catch(e){window.__t={fail:String(e&&e.stack||e)}}})()");
            string r = "null";
            for (int i = 0; i < 2400 && r == "null"; i++) { await Task.Delay(100); r = await view.CoreWebView2.ExecuteScriptAsync("window.__t"); }
            File.WriteAllText(TestOut + ".json", r);
            using (var f = File.Create(TestOut + ".png")) await view.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, f);
            Close();
        }
#endif
    }
}
