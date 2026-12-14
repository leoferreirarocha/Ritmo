using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Threading;
using static Ritmo.Data;

namespace Ritmo
{
    internal static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Preferences.Initialize();
            if (args.SequenceEqual(new[]{"--daily"})) return Schedule.Daily();
            using (var guard = new Mutex(true,@"Local\" + Schedule.Key, out bool acquired))
            {
                if (!acquired) { MessageBox.Show(Data.L("Ritmo is already open in this session.", "O Ritmo já está aberto nesta sessão."),"Ritmo"); return 0; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainWindow());
                return 0;
            }
        }
    }

    public class Request
    {
        public int id {get;set;}
        public string op {get;set;}
        public string path {get;set;}
        public Plan plan {get;set;}
        public Preferences preferences {get;set;}
    }
    public class MainWindow : Form
    {
        const string Root = "https://ritmo.invalid/";
        public readonly WebView2 View = new WebView2 {Dock=DockStyle.Fill,DefaultBackgroundColor=Color.FromArgb(247,248,251)};
        bool running;
        public MainWindow()
        {
            Text="Ritmo";
            Icon=Icon.ExtractAssociatedIcon(typeof(MainWindow).Assembly.Location);
            AutoScaleMode=AutoScaleMode.Dpi;
            AutoScaleDimensions=new SizeF(96F,96F);
            StartPosition=FormStartPosition.CenterScreen;
            MinimumSize=new Size(740,570);
            ClientSize=new Size(1210,835);
            Controls.Add(View);
            FormClosing += (s,e)=>{ if (running) e.Cancel=true; };
            Shown += async (s,e)=>{
                try {await Start();}
                catch(Exception ex) {MessageBox.Show(Data.L("Could not start Ritmo. Check Microsoft Edge WebView2.\n", "Não foi possível iniciar o Ritmo. Confira o Microsoft Edge WebView2.\n") + ex.Message,"Ritmo"); Close();}
            };
        }
        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int bytes);
        void UpdateFrame()
        {
            int dark=Preferences.Current.theme=="dark" ? 1 : 0;
            View.DefaultBackgroundColor=dark==1 ? Color.FromArgb(18,19,26) : Color.FromArgb(247,248,251);
            DwmSetWindowAttribute(Handle,20,ref dark,sizeof(int));
        }
        async Task Start()
        {
            UpdateFrame();
            var screen=Screen.FromControl(this).WorkingArea;
            if (Height>screen.Height || Width>screen.Width) WindowState=FormWindowState.Maximized;
            var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Home,"WebView"),
                new CoreWebView2EnvironmentOptions("--disable-background-networking --disable-component-update --disable-sync",Preferences.Current.language=="en"?"en-GB":"pt-BR"));
            await View.EnsureCoreWebView2Async(env);
            var core=View.CoreWebView2;
            core.Settings.AreDevToolsEnabled=false;
            core.Settings.AreDefaultContextMenusEnabled=false;
            core.Settings.AreBrowserAcceleratorKeysEnabled=false;
            core.Settings.IsStatusBarEnabled=false;
            core.Settings.IsPasswordAutosaveEnabled=false;
            core.Settings.IsGeneralAutofillEnabled=false;
            core.Settings.IsZoomControlEnabled=false;
            core.NavigationStarting+=(s,e)=>{if(e.Uri!=Root)e.Cancel=true;};
            core.NewWindowRequested+=(s,e)=>e.Handled=true;
            core.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
            core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
            core.WebResourceRequested+=(s,e)=>{
                string uri=e.Request.Uri;
                if (uri.StartsWith(Root,StringComparison.Ordinal))
                {
                    string path=uri==Root ? "index.html" : uri.Substring(Root.Length);
                    var input=Asset(path);
                    if (input!=null)
                    {
                        string type=Path.GetExtension(path) switch
                        {
                            ".html"=>"text/html; charset=utf-8", ".css"=>"text/css; charset=utf-8",
                            ".js"=>"text/javascript; charset=utf-8",".svg"=>"image/svg+xml",
                            ".woff2"=>"font/woff2", ".json"=>"application/json",_=>"application/octet-stream"
                        };
                        e.Response=env.CreateWebResourceResponse(input,200,"OK","Content-Type: "+type+"\r\nCache-Control: no-store");
                        return;
                    }
                }
                e.Response=env.CreateWebResourceResponse(null,404,"Not found","");
            };
            core.WebMessageReceived+=async (s,e)=>{
                if(e.Source!=Root) return;
                var req=Read<Request>(e.WebMessageAsJson);
                try
                {
                    var result=await Dispatch(req);
                    if(!IsDisposed) core.PostWebMessageAsJson(Json(new {req.id,result}));
                }
                catch(Exception ex)
                {
                    if(!IsDisposed) core.PostWebMessageAsJson(Json(new {req.id,error=ex.Message}));
                }
            };
            Resize += async (s,e)=>{
                try
                {
                    if(WindowState==FormWindowState.Minimized && !running)
                    {
                        View.Visible=false;
                        await core.TrySuspendAsync();
                        if (!IsDisposed && WindowState!=FormWindowState.Minimized) core.Resume();
                    }
                    else {core.Resume(); View.Visible=true;}
                }
                catch (InvalidOperationException) { if(!IsDisposed) View.Visible=true; }
            };
            core.Navigate(Root);
        }
        string Pick()
        {
            using (var dialog=new FolderBrowserDialog {Description=Data.L("Choose a project folder", "Selecione a pasta do projeto"),ShowNewFolderButton=true,
                SelectedPath=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)})
                return dialog.ShowDialog(this)==DialogResult.OK ? dialog.SelectedPath : "";
        }
        async Task<object> Dispatch(Request req)
        {
            switch(req.op)
            {
                case "start":
                    return await Task.Run(()=> {
                        var plan=Data.Load();
                        Project project=null;
                        string issue=null;
                        if (plan.path.Length>0)
                        {
                            try {project=Engine.Inspect(plan.path);}
                            catch(Exception ex) {issue=ex.Message;}
                        }
                        var active=Schedule.Active(plan);
                        return new {plan,draft=Data.ReadDraft(),project,issue,active,catalog=Languages,preferences=Preferences.Current,git=Publisher.Git!=null};
                    });
                case "draft":
                    if(!running) Data.SaveDraft(req.plan);
                    return null;
                case "split":return DailyPlan.Split(req.plan,req.plan.fixedTotal.Value,true);
                case "history":return await Task.Run(()=>Recent().ToArray());
                case "pick":return Pick();
            }
            Need(!running,Data.L("An operation is already running.", "Uma operação já está em andamento."));
            running=true;
            try
            {
                switch(req.op)
                {
                    case "preferences":
                        req.preferences.Apply();
                        UpdateFrame();
                        return Preferences.Current;
                    case "testAlert": Alerts.Test(); return true;
                    case "inspect":return await Task.Run(()=>Engine.Inspect(req.path));
                    case "create":return await Task.Run(()=>Engine.Create(req.path));
                    case "save":
                        await Task.Run(()=>Schedule.Apply(req.plan));
                        var persisted=Data.Load();
                        Data.SaveDraft(persisted);
                        return new {plan=persisted,active=Schedule.Active(persisted),project=Engine.Inspect(persisted.path)};
                    case "preview":return await Task.Run(()=>Engine.Run(req.plan,preview:true));
                    case "run":
                        return await Task.Run(()=>{
                            var report=Engine.Run(req.plan,progress:r=>{
                                int n=r.created;
                                BeginInvoke((Action)(()=>View.CoreWebView2.PostWebMessageAsJson(Json(new {progress=n}))));
                            });
                            Alerts.OnSuccess(report);
                            Log(report);
                            return report;
                        });
                    default:throw new InvalidOperationException(Data.L("Unknown operation.", "Operação desconhecida."));
                }
            }
            finally {running=false;}
        }
    }
}
