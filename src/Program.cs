using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Globalization;
using System.Reflection;
using System.Management;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyTitle("tinnos-debloat")]
[assembly: AssemblyDescription("Windows 11 provisioning and Teams removal")]
[assembly: AssemblyVersion("2.9.0.0")]

namespace TinnosDebloat
{
    public static class Payload
    {
        public static readonly string[] Files = { "Invoke-Provisioning.ps1", "Invoke-UserCleanup.ps1", "Provisioning.psm1", "Check-OfficeActivation.ps1", "config.example.json", "error-codes.json", "debloat-catalog.json" };
        public static void Validate()
        {
            foreach (string file in Files)
                using (Stream data = Assembly.GetExecutingAssembly().GetManifestResourceStream("Payload." + file))
                    if (data == null || data.Length == 0) throw new InvalidDataException("Missing embedded file: " + file);
        }
        public static string Quote(string value)
        {
            StringBuilder result = new StringBuilder("\""); int slashes = 0;
            foreach (char c in value)
            {
                if (c == '\\') { slashes++; continue; }
                result.Append('\\', c == '"' ? slashes * 2 + 1 : slashes);
                result.Append(c); slashes = 0;
            }
            result.Append('\\', slashes * 2); return result.Append('"').ToString();
        }
        public static string Extract()
        {
            Validate();
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "TinnosDebloat-Win11", "Runs");
            for (DirectoryInfo parent = new DirectoryInfo(root); parent != null; parent = parent.Parent)
                if (parent.Exists && (parent.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Redirected application directory: " + parent.FullName);
            DirectorySecurity acl = new DirectorySecurity(); acl.SetAccessRuleProtection(true, false);
            acl.SetOwner(new SecurityIdentifier("S-1-5-32-544"));
            foreach (string sid in new string[] { "S-1-5-18", "S-1-5-32-544" })
                acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid), FileSystemRights.FullControl,
                    InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier("S-1-5-32-545"), FileSystemRights.ReadAndExecute,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            Directory.CreateDirectory(root, acl); Directory.SetAccessControl(root, acl);
            string directory = Path.Combine(root, DateTime.UtcNow.ToString("yyyyMMddTHHmmss") + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory, acl);
            foreach (string file in Files)
                using (Stream data = Assembly.GetExecutingAssembly().GetManifestResourceStream("Payload." + file))
                using (FileStream destination = new FileStream(Path.Combine(directory, file), FileMode.CreateNew)) data.CopyTo(destination);
            return directory;
        }
        public static ProcessStartInfo Command(string directory, string config, string mode, string output)
        {
            if (mode != "Audit" && mode != "Plan" && mode != "Deploy") throw new ArgumentException("Unknown run mode.");
            return new ProcessStartInfo {
                FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "WindowsPowerShell", "v1.0", "powershell.exe"),
                // Per-process setting for this packaged app. GPO MachinePolicy/UserPolicy still win.
                Arguments = "-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File " + Quote(Path.Combine(directory, "Invoke-Provisioning.ps1"))
                    + " -ConfigPath " + Quote(Path.GetFullPath(config)) + " -Mode " + mode + " -OutputDirectory " + Quote(Path.GetFullPath(output)),
                WorkingDirectory = directory, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = new UTF8Encoding(false), StandardErrorEncoding = new UTF8Encoding(false)
            };
        }
    }

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length == 0) return Startup.RunGui(delegate { return Ui.CreatePersistent(); });
            CultureInfo english = CultureInfo.GetCultureInfo("en-US");
            CultureInfo.DefaultThreadCurrentCulture = english; CultureInfo.DefaultThreadCurrentUICulture = english;
            Thread.CurrentThread.CurrentCulture = english; Thread.CurrentThread.CurrentUICulture = english;
            try { Console.OutputEncoding = new UTF8Encoding(false); } catch (IOException) { }
            return CommandLine(args);
        }
        private static int CommandLine(string[] args)
        {
            string directory = null;
            try
            {
                string config = null, mode = "Audit", output = null;
                for (int i = 0; i < args.Length; i += 2)
                {
                    if (i + 1 >= args.Length) throw new ArgumentException("Expected --mode Audit|Plan|Deploy [--config file] [--output folder].");
                    switch (args[i]) {
                        case "--mode": mode = args[i + 1]; break;
                        case "--config": config = Path.GetFullPath(args[i + 1]); break;
                        case "--output": output = Path.GetFullPath(args[i + 1]); break;
                        default: throw new ArgumentException("Unknown option: " + args[i]);
                    }
                }
                directory = Payload.Extract();
                if (config == null) config = Path.Combine(directory, "config.example.json");
                if (output == null) output = Path.Combine(directory, "Work");
                using (Process process = new Process { StartInfo = Payload.Command(directory, config, mode, output) })
                {
                    object sync = new object();
                    DataReceivedEventHandler append = delegate(object sender, DataReceivedEventArgs e) {
                        if (e.Data != null) lock (sync) { Console.WriteLine(e.Data); }
                    };
                    process.OutputDataReceived += append; process.ErrorDataReceived += append;
                    process.Start(); process.BeginOutputReadLine(); process.BeginErrorReadLine(); process.WaitForExit();
                    return process.ExitCode;
                }
            }
            catch (Exception error) {
                Console.Error.WriteLine(ResultChannel.ErrorText("TNO-901", error.Message));
                return 1;
            }
        }
    }

    public static class ResultChannel
    {
        public const string Prefix = "TINNOS_RESULT:";
        public static string Decode(string line)
        {
            if (!line.StartsWith(Prefix, StringComparison.Ordinal)) throw new InvalidDataException("Missing result prefix.");
            return Encoding.UTF8.GetString(Convert.FromBase64String(line.Substring(Prefix.Length)));
        }
        public static JavaScriptSerializer Serializer() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 100 }; }
        public static string ErrorText(string code, string message)
        {
            using (Stream data = Assembly.GetExecutingAssembly().GetManifestResourceStream("Payload.error-codes.json"))
            using (StreamReader reader = new StreamReader(data))
            {
                Dictionary<string, object> catalog = Serializer().DeserializeObject(reader.ReadToEnd()) as Dictionary<string, object>;
                Dictionary<string, object> entry = catalog[code] as Dictionary<string, object>;
                return "[" + code + "] " + entry["Title"] + Environment.NewLine + message + Environment.NewLine + "Next step: " + entry["Action"];
            }
        }
    }

    public static class Startup
    {
        public static int RunGui(Func<Form> createForm) { return RunGui(createForm, ShowFailure); }
        public static int RunGui(Func<Form> createForm, Action<Exception> failure)
        {
            try {
                // Explorer-launched WinForms applications have no console handle.
                // Console.OutputEncoding must never be set on this startup path.
                CultureInfo english = CultureInfo.GetCultureInfo("en-US");
                CultureInfo.DefaultThreadCurrentCulture = english; CultureInfo.DefaultThreadCurrentUICulture = english;
                Thread.CurrentThread.CurrentCulture = english; Thread.CurrentThread.CurrentUICulture = english;
                Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                using (Form form = createForm()) { Application.Run(form); }
                return 0;
            } catch (Exception error) { failure(error); return 1; }
        }
        private static void ShowFailure(Exception error)
        {
            // Hard-coded fallback also works if embedded resources could not load.
            MessageBox.Show("[TNO-905] The application could not display its window." + Environment.NewLine
                + error.Message + Environment.NewLine + Environment.NewLine
                + "Use the latest complete executable. Include this message when reporting the problem.",
                "tinnos-debloat - Startup error", MessageBoxButtons.OK, MessageBoxIcon.Error,
                MessageBoxDefaultButton.Button1, MessageBoxOptions.DefaultDesktopOnly);
        }
    }

    public static class Ui
    {
        // Preview/test factories do not read or write the machine's baseline.
        public static Form Create() { return new MainForm(); }
        public static Form Create(HardwareIdentity hardware) { return new MainForm(hardware); }
        public static Form CreatePersistent() { return new MainForm(null, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "TinnosDebloat-Win11", "baseline.json")); }
    }

    public sealed class BaselineReading {
        public int Version { get; set; }
        public string Computer { get; set; }
        public string CapturedUtc { get; set; }
        public double CpuPercent { get; set; }
        public double RamPercent { get; set; }
    }
    public static class BaselineStore {
        private static void Validate(BaselineReading reading) {
            DateTime timestamp;
            if (reading == null || reading.Version != 1 || reading.Computer != Environment.MachineName ||
                !DateTime.TryParse(reading.CapturedUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out timestamp) ||
                double.IsNaN(reading.CpuPercent) || double.IsInfinity(reading.CpuPercent) || reading.CpuPercent < 0 || reading.CpuPercent > 100 ||
                double.IsNaN(reading.RamPercent) || double.IsInfinity(reading.RamPercent) || reading.RamPercent < 0 || reading.RamPercent > 100)
                throw new InvalidDataException("Invalid or different-computer baseline; the existing file was preserved.");
        }
        public static BaselineReading Load(string path) {
            if (!File.Exists(path)) return null;
            if (new FileInfo(path).Length > 16384) throw new InvalidDataException("Baseline file is too large.");
            string json = File.ReadAllText(path);
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            Dictionary<string, object> fields = serializer.DeserializeObject(json) as Dictionary<string, object>;
            foreach (string key in new string[] {"Version", "Computer", "CapturedUtc", "CpuPercent", "RamPercent"})
                if (fields == null || !fields.ContainsKey(key) || fields[key] == null) throw new InvalidDataException("Incomplete baseline file was preserved.");
            BaselineReading reading = serializer.Deserialize<BaselineReading>(json);
            Validate(reading); return reading;
        }
        public static BaselineReading Capture(string path, double cpu, double ram) {
            BaselineReading existing = Load(path); if (existing != null) return existing;
            BaselineReading reading = new BaselineReading { Version = 1, Computer = Environment.MachineName, CapturedUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture), CpuPercent = cpu, RamPercent = ram };
            Validate(reading);
            string folder = Path.GetDirectoryName(Path.GetFullPath(path));
            for (DirectoryInfo parent = new DirectoryInfo(folder); parent != null; parent = parent.Parent)
                if (parent.Exists && (parent.Attributes & FileAttributes.ReparsePoint) != 0) throw new IOException("Redirected baseline directory was preserved.");
            Directory.CreateDirectory(folder);
            string temporary = Path.Combine(folder, "baseline-" + Guid.NewGuid().ToString("N") + ".tmp");
            try {
                File.WriteAllText(temporary, new JavaScriptSerializer().Serialize(reading), new UTF8Encoding(false));
                try { File.Move(temporary, path); }
                catch (IOException) { existing = Load(path); if (existing == null) throw; return existing; }
                return reading;
            } finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }

    public sealed class HardwareIdentity {
        public string Vendor {get;private set;}
        public bool Portable {get;private set;}
        public HardwareIdentity(string manufacturer, bool portable) {
            string value = (manufacturer ?? "").Trim().ToUpperInvariant();
            Vendor = value.Contains("DELL") ? "Dell" : value.Contains("ASUS") || value.Contains("ASUSTEK") ? "ASUS" : "";
            Portable = portable;
        }
        public static HardwareIdentity Detect() {
            string manufacturer = ""; bool portable = false;
            try {
                EnumerationOptions options = new EnumerationOptions {Timeout = TimeSpan.FromSeconds(4)};
                using (ManagementObjectSearcher search = new ManagementObjectSearcher("root\\CIMV2", "SELECT Manufacturer FROM Win32_ComputerSystem", options))
                using (ManagementObjectCollection rows = search.Get()) foreach (ManagementObject row in rows) using(row) {manufacturer = Convert.ToString(row["Manufacturer"]); break;}
                using (ManagementObjectSearcher search = new ManagementObjectSearcher("root\\CIMV2", "SELECT ChassisTypes FROM Win32_SystemEnclosure", options))
                using (ManagementObjectCollection rows = search.Get()) foreach (ManagementObject row in rows) using(row) {
                    ushort[] types = row["ChassisTypes"] as ushort[];
                    if (types != null) foreach (ushort type in types) if (Array.IndexOf(new ushort[]{8,9,10,14,30,31,32},type)>=0) portable=true;
                }
            } catch { /* Unknown OEM never enables another vendor's cleanup actions. */ }
            return new HardwareIdentity(manufacturer, portable);
        }
    }

    internal sealed class RowRemoveButton : Button {
        public Func<Color> RowColor;
        private bool hover;
        public RowRemoveButton() {
            FlatStyle=FlatStyle.Flat; FlatAppearance.BorderSize=0; UseVisualStyleBackColor=false;
            FlatAppearance.MouseOverBackColor=Color.Transparent; FlatAppearance.MouseDownBackColor=Color.Transparent;
            Cursor=Cursors.Hand; Text="";
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer,true);
            MouseEnter+=delegate {hover=true;Invalidate();};MouseLeave+=delegate {hover=false;Invalidate();};
        }
        protected override void OnPaintBackground(PaintEventArgs e) {e.Graphics.Clear(RowColor==null?BackColor:RowColor());}
        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int x=Width/2,y=Height/2;
            using(Pen stroke=new Pen(hover || (Focused && ShowFocusCues)?Color.FromArgb(237,146,130):Color.Gainsboro,1.3f)) {
                e.Graphics.DrawLine(stroke,x-4,y-4,x+4,y+4);e.Graphics.DrawLine(stroke,x+4,y-4,x-4,y+4);
            }

        }
    }

    internal sealed class ChoiceList : CheckedListBox
    {
        private readonly ToolTip hint = new ToolTip();
        public Func<int,bool> CanRemove;
        public Action<int> RemoveRow;
        private readonly Dictionary<object,Button> removeButtons = new Dictionary<object,Button>();
        public void SyncRemoveButtons() {
            if (!IsHandleCreated || CanRemove == null) return;
            List<object> stale = new List<object>();
            foreach(var entry in removeButtons) if(!Items.Contains(entry.Key)) stale.Add(entry.Key);
            foreach(object item in stale) {removeButtons[item].Dispose();removeButtons.Remove(item);}
            for(int i=0;i<Items.Count;i++) if(CanRemove(i)) {
                object item=Items[i];Button button;
                if(!removeButtons.TryGetValue(item,out button)) {
                    button=new RowRemoveButton {Text="\u00d7",Size=new Size(30,30),FlatStyle=FlatStyle.Flat,BackColor=BackColor,ForeColor=Color.Gainsboro,Font=new Font("Segoe UI",15),Cursor=Cursors.Hand,AccessibleName="Remove "+item.ToString()};
                    button.FlatAppearance.BorderSize=0;
                    ((RowRemoveButton)button).RowColor=delegate {int index=Items.IndexOf(item);return index>=0 && GetItemChecked(index)?Color.FromArgb(43,62,59):Color.FromArgb(35,51,53);};
                    button.Click+=delegate {int index=Items.IndexOf(item);if(Enabled && index>=0 && RemoveRow!=null)RemoveRow(index);};
                    removeButtons.Add(item,button);Controls.Add(button);
                }
                Rectangle row=GetItemRectangle(i);button.Bounds=new Rectangle(ClientSize.Width-43,row.Top+(row.Height-30)/2,30,30);
                button.Visible=button.Top>=0 && button.Bottom<=ClientSize.Height;button.Invalidate();
            }
        }
        protected override void WndProc(ref Message message) {base.WndProc(ref message);if(message.Msg==0xf || message.Msg==0x115 || message.Msg==0x20a || message.Msg==5)SyncRemoveButtons();}
        protected override void OnKeyDown(KeyEventArgs e) {if(e.KeyCode==Keys.Delete && SelectedIndex>=0 && CanRemove!=null && CanRemove(SelectedIndex) && RemoveRow!=null) {RemoveRow(SelectedIndex);e.Handled=true;return;}base.OnKeyDown(e);}
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
        public int RowHeight { get { return Math.Max(Name == "installList" ? 70 : 40, Font.Height + 16); } }
        public ChoiceList()
        {
            Dock = DockStyle.Fill; CheckOnClick = true; IntegralHeight = false;
            BorderStyle = BorderStyle.None; BackColor = Color.FromArgb(31, 46, 49);
            ForeColor = Color.FromArgb(225, 230, 233); Font = new Font("Segoe UI", 10.5f);
            MouseMove += delegate(object sender, MouseEventArgs e) {
                int index = IndexFromPoint(e.Location); string label = index < 0 ? "" : Items[index].ToString();
                if (hint.GetToolTip(this) != label) hint.SetToolTip(this, label);
            };
        }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); SendMessage(Handle, 0x1a0, IntPtr.Zero, new IntPtr(RowHeight)); }
        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= Items.Count) return;
            using (SolidBrush fill = new SolidBrush(BackColor)) e.Graphics.FillRectangle(fill,e.Bounds);
            if (Name == "installList") {
                Rectangle card = new Rectangle(e.Bounds.X+2,e.Bounds.Y+4,Math.Max(12,e.Bounds.Width-7),Math.Max(12,e.Bounds.Height-8));
                using(var shape=Visuals.Rounded(card,12)) {
                    using(SolidBrush fill=new SolidBrush(GetItemChecked(e.Index)?Color.FromArgb(43,62,59):Color.FromArgb(35,51,53)))e.Graphics.FillPath(fill,shape);
                    using(Pen edge=new Pen(GetItemChecked(e.Index)?Color.FromArgb(104,114,78):Color.FromArgb(46,64,63)))e.Graphics.DrawPath(edge,shape);
                }
            } else using(SolidBrush fill=new SolidBrush((e.State & DrawItemState.Selected)!=0?Color.FromArgb(38,55,55):BackColor))e.Graphics.FillRectangle(fill,e.Bounds);
            {
            Rectangle box = new Rectangle(e.Bounds.X + 7, e.Bounds.Y + (e.Bounds.Height - 17) / 2, 17, 17);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (System.Drawing.Drawing2D.GraphicsPath shape = Visuals.Rounded(box, 4)) {
                using (SolidBrush fill = new SolidBrush(GetItemChecked(e.Index) ? Color.FromArgb(214, 177, 94) : Color.FromArgb(34, 42, 48))) e.Graphics.FillPath(fill, shape);
                using (Pen outline = new Pen(GetItemChecked(e.Index) ? Color.FromArgb(214, 177, 94) : Color.FromArgb(83, 96, 104))) e.Graphics.DrawPath(outline, shape);
            }
            if (GetItemChecked(e.Index)) using (Pen tick = new Pen(Color.FromArgb(20, 26, 30), 2))
                e.Graphics.DrawLines(tick, new Point[] { new Point(box.X + 4, box.Y + 8), new Point(box.X + 7, box.Y + 11), new Point(box.X + 13, box.Y + 5) });
            }
            TextRenderer.DrawText(e.Graphics, Items[e.Index].ToString(), Font,
                new Rectangle(e.Bounds.X + 36, e.Bounds.Y, Math.Max(1, e.Bounds.Width - (CanRemove!=null && CanRemove(e.Index)?85:43)), e.Bounds.Height), Enabled ? ForeColor : Color.Gray,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
        protected override void Dispose(bool disposing) { if (disposing) hint.Dispose(); base.Dispose(disposing); }
    }
    internal static class Visuals
    {
        public static System.Drawing.Drawing2D.GraphicsPath Rounded(Rectangle bounds, int radius)
        {
            System.Drawing.Drawing2D.GraphicsPath path = new System.Drawing.Drawing2D.GraphicsPath();
            int d = Math.Max(2, Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height)));
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90); path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90); path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90); path.CloseFigure(); return path;
        }
    }
    internal sealed class SurfaceCard : Panel
    {
        public SurfaceCard() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); BackColor = Color.FromArgb(19, 31, 34); Padding = new Padding(18); }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (System.Drawing.Drawing2D.GraphicsPath path = Visuals.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 15)) {
                using (System.Drawing.Drawing2D.LinearGradientBrush fill = new System.Drawing.Drawing2D.LinearGradientBrush(ClientRectangle, Color.FromArgb(37, 51, 51), Color.FromArgb(23, 30, 33), 75f)) e.Graphics.FillPath(fill, path);
                using (Pen edge = new Pen(Color.FromArgb(43, 52, 59))) e.Graphics.DrawPath(edge, path);
            }
        }
    }
    internal sealed class ExpeditionNav : Button {
        public string Subtitle, Glyph;
        private bool selected, hovered;
        private float blend;
        private readonly System.Windows.Forms.Timer animation = new System.Windows.Forms.Timer {Interval=16};
        public bool Selected {get {return selected;} set {selected=value;animation.Start();Invalidate();}}
        private static Color Mix(Color a, Color b, float t) {return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));}
        public ExpeditionNav(string title,string subtitle,string glyph) {
            Text=title; Subtitle=subtitle; Glyph=glyph; Size=new Size(236,68); FlatStyle=FlatStyle.Flat; FlatAppearance.BorderSize=0;
            Cursor=Cursors.Hand; Margin=new Padding(8,4,8,4); AccessibleName=title+": "+subtitle;
            MouseEnter+=delegate {hovered=true;animation.Start();};MouseLeave+=delegate {hovered=false;animation.Start();};
            animation.Tick+=delegate {float target=selected?1f:hovered?.14f:0f;blend+=(target-blend)*.24f;if(Math.Abs(target-blend)<.006f){blend=target;animation.Stop();}Invalidate();};
            SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
        }
        protected override void OnPaint(PaintEventArgs e) {
            Graphics g=e.Graphics; g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.Clear(Color.FromArgb(25,43,47));
            Rectangle box=new Rectangle(0,0,Width-1,Height-1);
            using(var shape=Visuals.Rounded(box,12)) using(var brush=new SolidBrush(Mix(Color.FromArgb(25,43,47),Color.FromArgb(228,221,197),blend))) g.FillPath(brush,shape);
            Color ink=Mix(Color.FromArgb(211,222,218),Color.FromArgb(32,49,48),blend);
            using(Font icon=new Font("Segoe MDL2 Assets",16)) TextRenderer.DrawText(g,Glyph,icon,new Rectangle(13,18,28,28),Selected?ink:Color.FromArgb(214,177,94),TextFormatFlags.VerticalCenter);
            using(Font title=new Font("Segoe UI Semibold",10)) TextRenderer.DrawText(g,Text,title,new Rectangle(51,10,Width-55,24),ink,TextFormatFlags.EndEllipsis);
            using(Font sub=new Font("Segoe UI",8)) TextRenderer.DrawText(g,Subtitle,sub,new Rectangle(51,36,Width-55,19),Selected?Color.FromArgb(75,91,83):Color.FromArgb(133,158,154),TextFormatFlags.EndEllipsis);
            if(Focused) ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(box,-4,-4),ink,BackColor);
        }
        protected override void Dispose(bool disposing) {if(disposing)animation.Dispose();base.Dispose(disposing);}
    }
    internal sealed class ExpeditionDashboard : Control {
        private readonly List<float> samples = new List<float>();
        private float cpu = -1, ram = -1, beforeCpu = -1, beforeRam = -1, afterCpu = -1, afterRam = -1;
        public void Observe(float processor, float memory, float baselineCpu, float baselineRam, float finalCpu, float finalRam) {
            cpu = processor; ram = memory; beforeCpu = baselineCpu; beforeRam = baselineRam; afterCpu = finalCpu; afterRam = finalRam;
            if (cpu >= 0) { samples.Add(cpu); if (samples.Count > 40) samples.RemoveAt(0); }
            AccessibleDescription = "CPU " + cpu.ToString("0") + " percent; RAM " + ram.ToString("0") + " percent. Before and after readings are measurements, not guaranteed savings.";
            Invalidate();
        }
        public ExpeditionDashboard() {
            Name = "systemOverview"; AccessibleName = "System overview charts"; Dock = DockStyle.Fill;
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
        private static void TextAt(Graphics g, string text, Rectangle bounds, float size, Color color) {
            using(Font font = new Font("Segoe UI", size)) TextRenderer.DrawText(g, text, font, bounds, color, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
        private static void Ring(Graphics g, Rectangle bounds, float value, string label, Color tint) {
            using(Pen track = new Pen(Color.FromArgb(46,65,65), 7)) g.DrawArc(track,bounds,-90,360);
            if(value >= 0) using(Pen arc = new Pen(tint,7) {StartCap=System.Drawing.Drawing2D.LineCap.Round,EndCap=System.Drawing.Drawing2D.LineCap.Round}) g.DrawArc(arc,bounds,-90,Math.Max(.1f,Math.Min(100,value))*3.6f);
            TextAt(g,value < 0 ? "--" : value.ToString("0")+"%", bounds, 19,Color.FromArgb(228,235,229));
            TextAt(g,label,new Rectangle(bounds.X,bounds.Bottom+8,bounds.Width,20),8,tint);
        }
        protected override void OnPaint(PaintEventArgs e) {
            Graphics g=e.Graphics;g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Color muted=Color.FromArgb(143,165,157),gold=Color.FromArgb(214,177,94),mint=Color.FromArgb(108,196,168);
            int w=ClientSize.Width,h=ClientSize.Height;
            if(w<40 || h<60)return;
            int diameter=Math.Max(35,Math.Min(82,h/4));
            Ring(g,new Rectangle(w/4-diameter/2,10,diameter,diameter),cpu,"CPU",gold);
            Ring(g,new Rectangle(w*3/4-diameter/2,10,diameter,diameter),ram,"RAM",mint);
            int top=diameter+49, plotHeight=Math.Max(20,h-top-107);
            Rectangle plot=new Rectangle(24,top,Math.Max(12,w-48),plotHeight);
            for(int i=0;i<3;i++)using(Pen grid=new Pen(Color.FromArgb(45,62,62)))g.DrawLine(grid,plot.Left,plot.Top+i*plot.Height/2,plot.Right,plot.Top+i*plot.Height/2);
            if(samples.Count>1) {
                PointF[] points=new PointF[samples.Count];
                for(int i=0;i<points.Length;i++) points[i]=new PointF(plot.Left+i*plot.Width/(float)(points.Length-1),plot.Bottom-Math.Min(100,samples[i])*plot.Height/100f);
                using(var area=new System.Drawing.Drawing2D.GraphicsPath()) {
                    area.AddLines(points);area.AddLine(points[points.Length-1],new PointF(plot.Right,plot.Bottom));area.AddLine(new PointF(plot.Right,plot.Bottom),new PointF(plot.Left,plot.Bottom));area.CloseFigure();
                    using(var fill=new System.Drawing.Drawing2D.LinearGradientBrush(plot,Color.FromArgb(95,214,177,94),Color.FromArgb(0,214,177,94),90f))g.FillPath(fill,area);
                }
                using(Pen line=new Pen(gold,2))g.DrawLines(line,points);
            }
            TextAt(g,"CPU / live",new Rectangle(0,plot.Bottom+3,w,18),8,muted);
            int y=plot.Bottom+28;
            TextAt(g,afterRam>=0 ? "BEFORE / AFTER" : "BEFORE / LIVE",new Rectangle(0,y,w,18),8,muted);
            float[] values={beforeCpu,afterRam>=0?afterCpu:cpu,beforeRam,afterRam>=0?afterRam:ram};
            for(int i=0;i<4;i++) {
                int group=i/2;int x=65+(i%2)*((w-90)/2);int width=Math.Max(10,(w-110)/2);
                Rectangle track=new Rectangle(x,y+25+group*19,width,7);
                using(SolidBrush brush=new SolidBrush(Color.FromArgb(46,65,65)))g.FillRectangle(brush,track);
                if(values[i]>=0)using(SolidBrush brush=new SolidBrush(i%2==0?Color.FromArgb(111,130,123):group==0?gold:mint))g.FillRectangle(brush,new Rectangle(track.X,track.Y,(int)(width*Math.Min(100,values[i])/100),7));
            }
            TextAt(g,"CPU",new Rectangle(12,y+20,45,18),7,muted);TextAt(g,"RAM",new Rectangle(12,y+39,45,18),7,muted);
        }
    }

    internal sealed class CleanupSection : Panel
    {
        public readonly ChoiceList List = new ChoiceList();
        public readonly Button Toggle;
        private readonly string title;
        public bool Expanded { get; private set; }
        public CleanupSection(string name, string label, bool expanded)
        {
            Name = "group" + name; title = label; BackColor = Color.FromArgb(31, 46, 49); Margin = new Padding(0, 0, 0, 9);
            Toggle = new Button { Name = "toggle" + name, TextAlign = ContentAlignment.MiddleLeft, FlatStyle = FlatStyle.Flat, Dock = DockStyle.Top,
                Height = 42, BackColor = Color.FromArgb(34, 42, 48), ForeColor = Color.FromArgb(225, 230, 233), Font = new Font("Segoe UI Semibold", 10) };
            Toggle.Cursor = Cursors.Hand; Toggle.FlatAppearance.BorderSize = 0; Toggle.FlatAppearance.MouseOverBackColor = Color.FromArgb(43, 53, 61);
            List.Name = "cleanup" + name; List.Dock = DockStyle.Fill;
            Controls.Add(List); Controls.Add(Toggle); Expanded = expanded;
            Toggle.Click += delegate { SetExpanded(!Expanded); };
        }
        public void SetExpanded(bool expanded)
        {
            Expanded = expanded; List.Visible = expanded;
            Toggle.Text = (expanded ? "\u2304  " : "\u203a  ") + title + "   " + List.Items.Count;
            Toggle.AccessibleName = title + (expanded ? " expanded" : " collapsed");
            Height = 42 + (expanded ? Math.Min(248, List.Items.Count * List.RowHeight + 4) : 0);
        }
    }

    internal sealed class DesktopPreview : Control
    {
        private Image wallpaper;
        private string imagePath = "";
        private string[] programs = new string[0];
        public string WallpaperPath { get { return imagePath; } }
        public string[] Programs { get { return (string[])programs.Clone(); } }
        public bool Moss, DesktopIcons, Translucent, ImageOnly, EmptyTaskbar;
        public DesktopPreview()
        {
            Name = "desktopPreview"; Dock = DockStyle.Fill; BackColor = Color.FromArgb(31, 46, 49);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }
        public void UpdateDesktop(string path, string[] selectedPrograms)
        {
            if (path != imagePath) {
                Image next = null;
                if (path != "" && File.Exists(path)) using (Image source = Image.FromFile(path)) next = new Bitmap(source);
                if (wallpaper != null) wallpaper.Dispose(); wallpaper = next; imagePath = path;
            }
            programs = selectedPrograms;
            AccessibleDescription = "Desktop preview. Wallpaper: " + (path == "" ? "Default preview" : Path.GetFileName(path)) + ". Taskbar apps: " + (EmptyTaskbar ? "None pinned" : string.Join(", ", programs));
            Invalidate();
        }
        public readonly Dictionary<string, string> IconFiles = new Dictionary<string, string>();
        private void AppIcon(Graphics g, string app, Rectangle rect)
        {
            string resource = app == "Google Chrome" ? "Chrome" : app == "Google Drive" ? "Drive" : "";
            if (resource != "") using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Brand." + resource + ".png")) {
                if (stream != null) using (Image logo = Image.FromStream(stream)) {g.DrawImage(logo, rect); return;}
            }
            string file; if (!IconFiles.TryGetValue(app, out file)) file = app;
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string x86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string[] candidates = app == "Google Chrome" ? new string[] {Path.Combine(pf, "Google/Chrome/Application/chrome.exe"), Path.Combine(x86, "Google/Chrome/Application/chrome.exe")} :
                app == "Microsoft 365" ? new string[] {Path.Combine(pf, "Microsoft Office/root/Office16/WINWORD.EXE")} : new string[] {file};
            foreach (string path in candidates) if (File.Exists(path)) {try {using (Icon icon = Icon.ExtractAssociatedIcon(path)) {g.DrawIcon(icon, rect); return;}} catch {}}
            using (Icon icon = (Icon)SystemIcons.Application.Clone()) g.DrawIcon(icon, rect);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); Graphics g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int width = Math.Max(20, ClientSize.Width - 4), height = Math.Max(60, ClientSize.Height - 22);
            Rectangle screen = new Rectangle(2, 14, width - 4, height);
            using (System.Drawing.Drawing2D.GraphicsPath shape = Visuals.Rounded(screen, 11)) {
                System.Drawing.Drawing2D.GraphicsState state = g.Save(); g.SetClip(shape);
                if (wallpaper != null) {
                    float scale = Math.Max((float)screen.Width / wallpaper.Width, (float)screen.Height / wallpaper.Height);
                    float w = wallpaper.Width * scale, h = wallpaper.Height * scale;
                    g.DrawImage(wallpaper, screen.X + (screen.Width - w) / 2, screen.Y + (screen.Height - h) / 2, w, h);
                } else {
                    using (System.Drawing.Drawing2D.LinearGradientBrush sky = new System.Drawing.Drawing2D.LinearGradientBrush(screen,
                        Moss ? Color.FromArgb(72, 104, 96) : Color.FromArgb(28, 61, 77), Color.FromArgb(13, 30, 37), 65f)) g.FillRectangle(sky, screen);
                    using (SolidBrush hill = new SolidBrush(Color.FromArgb(55, 111, 108))) g.FillEllipse(hill, screen.X - width / 2, screen.Y + height / 3, width + width / 2, height * 2);
                    using (SolidBrush hill = new SolidBrush(Color.FromArgb(30, 73, 77))) g.FillEllipse(hill, screen.X + width / 3, screen.Y + height / 2, width, height);
                }
                if (!ImageOnly && DesktopIcons) using (SolidBrush white = new SolidBrush(Color.FromArgb(205, 222, 230))) {
                    g.FillRectangle(white, screen.X + 13, screen.Y + 15, 13, 17); g.FillRectangle(white, screen.X + 13, screen.Y + 51, 13, 17);
                }
                if(!ImageOnly) {
                Rectangle taskbar = new Rectangle(screen.X, screen.Bottom - 36, screen.Width, 36);
                using (SolidBrush fill = new SolidBrush(Color.FromArgb(Translucent ? 100 : 238, 19, 27, 34))) g.FillRectangle(fill, taskbar);
                int count = 1 + (EmptyTaskbar ? 0 : programs.Length), gap = Math.Min(30, Math.Max(6, screen.Width / Math.Max(1, count))), x = screen.X + (screen.Width - count * gap) / 2;
                using (SolidBrush win = new SolidBrush(Color.FromArgb(98, 184, 235))) {
                    g.FillRectangle(win, x, taskbar.Y + 10, 7, 7); g.FillRectangle(win, x + 9, taskbar.Y + 10, 7, 7);
                    g.FillRectangle(win, x, taskbar.Y + 19, 7, 7); g.FillRectangle(win, x + 9, taskbar.Y + 19, 7, 7);
                }
                if (!EmptyTaskbar) for (int i = 0; i < programs.Length; i++) AppIcon(g, programs[i], new Rectangle(x + (i + 1) * gap, taskbar.Y + 10, 17, 17));
                }
                g.Restore(state);
                using (Pen edge = new Pen(Color.FromArgb(67, 82, 91))) g.DrawPath(edge, shape);
            }
        }
        protected override void Dispose(bool disposing) { if (disposing && wallpaper != null) wallpaper.Dispose(); base.Dispose(disposing); }
    }

    internal sealed class MainForm : Form
    {
        private static readonly Color Background = Color.FromArgb(19, 31, 34);
        private static readonly Color Surface = Color.FromArgb(31, 46, 49);
        private static readonly Color Accent = Color.FromArgb(214, 177, 94);
        private readonly ChoiceList equipment = new ChoiceList { Name = "installList" };
        private readonly ChoiceList imageChoices = new ChoiceList { Name = "imageChoices", Visible = false };
        private readonly Button start = ActionButton("Run");
        private readonly TextBox log = new TextBox { Name = "liveLog", Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Both,
            WordWrap = false, BackColor = Surface, ForeColor = Color.Gainsboro, BorderStyle = BorderStyle.None };
        private readonly TextBox errors = new TextBox { Name = "errorDetails", Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical,
            WordWrap = true, BackColor = Surface, ForeColor = Color.Gainsboro, BorderStyle = BorderStyle.None };
        private HardwareIdentity hardware;
        private bool hardwareReady;
        private readonly FlowLayoutPanel cleanupHost = new FlowLayoutPanel { Name = "cleanupSections", Dock = DockStyle.Fill, AutoScroll = true, WrapContents = false,
            FlowDirection = FlowDirection.TopDown, Margin = Padding.Empty, BackColor = Surface };
        private readonly List<CleanupSection> sections = new List<CleanupSection>();
        private readonly Dictionary<string, bool> cleanupSelection = new Dictionary<string, bool>();
        private readonly List<CleanupItem> cleanupItems = new List<CleanupItem>();
        private readonly List<Button> selectionButtons = new List<Button>();
        private readonly HashSet<string> displayedIssues = new HashSet<string>();
        private readonly TabControl detailTabs = new TabControl { Name = "detailTabs", Dock = DockStyle.Fill, Visible = true };
        private readonly Label status = new Label { Name = "currentTask", Text = "", Dock = DockStyle.Top, Height = 35, ForeColor = Color.Silver };
        private readonly ProgressBar progress = new ProgressBar { Dock = DockStyle.Bottom, Height = 3, Visible = false };
        private readonly DesktopPreview desktopPreview = new DesktopPreview();
        private readonly DesktopPreview wallpaperPreview = new DesktopPreview {Name="wallpaperPreview",ImageOnly=true};
        private readonly DesktopPreview lockScreenPreview = new DesktopPreview {Name="lockScreenPreview",ImageOnly=true};
        private readonly CheckBox[] imageChecks = new CheckBox[2];
        private readonly Panel[] imageRows = new Panel[2];
        private bool syncingImageRows;
        private readonly TableLayoutPanel layout = new TableLayoutPanel();
        private string wallpaperPath = "", lockScreenPath = "";
        private readonly CheckBox pinApps = new CheckBox { Text = "Pin installed apps to taskbar (next sign-in)", Checked = false, AutoSize = true, ForeColor = Color.Gainsboro };
        private readonly System.Windows.Forms.Timer metricsTimer = new System.Windows.Forms.Timer { Interval = 3000 };
        private PerformanceCounter cpuCounter;
        private double beforeCpu = -1, afterMemory = -1, afterCpu = -1;
        private double beforeRamPercent = -1;
        private readonly string baselinePath;
        private readonly Stopwatch metricsWarmup = Stopwatch.StartNew();
        private bool baselineFailed;
        private bool captureAfter;
        private readonly Panel pageHost = new Panel { Dock = DockStyle.Fill };
        private readonly List<Control> pages = new List<Control>();
        private readonly List<ExpeditionNav> navigation = new List<ExpeditionNav>();
        private readonly ExpeditionDashboard dashboard = new ExpeditionDashboard();

        private bool syncingImages, refreshingCleanup;
        public Func<bool, string> ImagePicker { get; set; }
        public Func<bool> ConfirmLockScreen { get; set; }
        public Func<bool> ConfirmRun { get; set; }
        public Action<string, MessageBoxIcon> NotifyCompletion { get; set; }
        private Process running;
        private string directory, output;
        private bool receivedResult, completionNotified, restartRequired;
        private string resultStatus = "";
        private string primaryCode = "";
        private sealed class CleanupItem {
            public string Id, Label, Vendor, Group, InstallerPath; public bool DefaultSelected;
            public override string ToString() { return Label; }
        }

        public MainForm() : this(null) {}
        public MainForm(HardwareIdentity identity) : this(identity, null) {}
        public MainForm(HardwareIdentity identity, string storedBaselinePath)
        {
            baselinePath = storedBaselinePath;
            hardware = identity ?? new HardwareIdentity("",false); hardwareReady = identity != null;
            KeyPreview=true;
            Text = "tinnos-debloat"; BackColor = Background; ForeColor = Color.White;
            Font = new Font("Segoe UI", 10); ClientSize = new Size(Math.Min(1420, Screen.PrimaryScreen.WorkingArea.Width - 48), Math.Min(790, Screen.PrimaryScreen.WorkingArea.Height - 70)); MinimumSize = new Size(1200, 700);
            using (Stream icon = Assembly.GetExecutingAssembly().GetManifestResourceStream("Brand.app.ico")) Icon = new Icon(icon);
            StartPosition = FormStartPosition.CenterScreen;
            layout.Dock = DockStyle.Fill; layout.Padding = new Padding(20, 18, 20, 18); layout.ColumnCount = 1; layout.RowCount = 4;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0)); layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0)); layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
            equipment.Items.Add(new CleanupItem { Id = "GoogleDrive", Label = "Google Drive" }, true);
            equipment.Items.Add(new CleanupItem { Id = "Office", Label = "Microsoft 365 Office" }, true);
            equipment.Items.Add(new CleanupItem { Id = "Chrome", Label = "Google Chrome" }, true);
            equipment.Items.Add(new CleanupItem { Id = "TranslucentTB", Label = "TranslucentTB" }, false);
            imageChoices.Items.Add(new CleanupItem { Id = "Wallpaper", Label = "Wallpaper" }, false);
            imageChoices.Items.Add(new CleanupItem { Id = "LockScreen", Label = "Lock screen" }, false);
            ImagePicker = BrowseImage;
            ConfirmRun=delegate {return MessageBox.Show(this,"Run the selected installations and Debloat actions? Windows settings and installed applications may change.","Confirm Debloat",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;};
            ConfirmLockScreen = delegate { return MessageBox.Show(this, "Use this image on the lock screen as well?", "Lock screen", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes; };
            NotifyCompletion=delegate(string message, MessageBoxIcon icon) { MessageBox.Show(this,message,"Debloat finished",MessageBoxButtons.OK,icon); };
            pinApps.CheckedChanged += delegate { if (pinApps.Checked) SetCleanupChecked("EmptyTaskbar", false); };
            equipment.ItemCheck += EquipmentChanged; imageChoices.ItemCheck += EquipmentChanged;
            TableLayoutPanel gear = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 4, ColumnCount = 1, Margin = Padding.Empty, BackColor = Surface };
            gear.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));gear.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));gear.RowStyles.Add(new RowStyle(SizeType.Percent, 100));gear.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
            gear.Controls.Add(pinApps,0,0);pinApps.Anchor=AnchorStyles.Left;
            equipment.CanRemove=delegate(int index){return ((CleanupItem)equipment.Items[index]).InstallerPath!=null;};
            equipment.RemoveRow=delegate(int index){RemoveLocalInstaller(((CleanupItem)equipment.Items[index]).InstallerPath);};
            gear.Controls.Add(SelectionRow("gear", delegate { SelectAllGear(true); }, delegate { SelectAllGear(false); }),0,1);gear.Controls.Add(equipment,0,2);
            TableLayoutPanel wasps = new TableLayoutPanel {Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,Margin=Padding.Empty,BackColor=Surface};
            wasps.RowStyles.Add(new RowStyle(SizeType.Absolute,43));wasps.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            wasps.Controls.Add(SelectionRow("cleanup", delegate { SelectAllCleanup(true); }, delegate { SelectAllCleanup(false); }));wasps.Controls.Add(cleanupHost);
            foreach (string name in new string[] { "Apps", "Services", "Appearance" }) {
                CleanupSection section = new CleanupSection(name, name == "Appearance" ? "UI" : name, name == "Apps");
                sections.Add(section); cleanupHost.Controls.Add(section);
                section.List.ItemCheck += delegate(object sender, ItemCheckEventArgs e) {
                    if (!refreshingCleanup) {
                        ChoiceList list = (ChoiceList)sender; CleanupItem item = (CleanupItem)list.Items[e.Index];
                        cleanupSelection[item.Id] = e.NewValue == CheckState.Checked;
                        if (item.Id == "EmptyTaskbar" && e.NewValue == CheckState.Checked) pinApps.Checked = false;
                        RefreshPreview();
                    }
                };
            }
            cleanupHost.SizeChanged += delegate { SizeSections(); };
            SplitContainer choices=new SplitContainer {Name="workspaceColumns",Dock=DockStyle.Fill,Size=new Size(ClientSize.Width-40,ClientSize.Height-36),Orientation=Orientation.Vertical,SplitterWidth=8,BackColor=Background};
            choices.Panel1MinSize=230;choices.Panel2MinSize=620;choices.SplitterDistance=260;
            SplitContainer workspaceSplit=new SplitContainer {Name="workspaceDivider",Dock=DockStyle.Fill,Size=new Size(Math.Max(630,ClientSize.Width-308),ClientSize.Height-36),Orientation=Orientation.Vertical,SplitterWidth=8,BackColor=Background};
            workspaceSplit.Panel1MinSize=300;workspaceSplit.Panel2MinSize=280;workspaceSplit.SplitterDistance=(int)(workspaceSplit.Width*.56);
            choices.Panel2.Controls.Add(workspaceSplit);
            TableLayoutPanel sidebar=new TableLayoutPanel {Name="sidebar",Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Margin=Padding.Empty,BackColor=Color.FromArgb(25,43,47),Padding=new Padding(0,8,0,8)};
            for(int i=0;i<3;i++)sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute,76));
            sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute,88));sidebar.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            Button add=ActionButton("+  Add installer");
            add.Name="addInstallerButton";add.Dock=DockStyle.Fill;add.Font=new Font("Segoe UI Semibold",12);add.BackColor=Color.FromArgb(43,62,59);
            add.Click+=delegate {using(OpenFileDialog picker=new OpenFileDialog {Multiselect=true,Filter="Installers|*.exe;*.msi;*.msix;*.appx;*.msixbundle;*.appxbundle;*.reg",CheckFileExists=true}) {if(picker.ShowDialog(this)==DialogResult.OK)AddLocalInstallers(picker.FileNames);}};
            gear.Controls.Add(add,0,3);
            TableLayoutPanel wallpaperPage=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty};
            wallpaperPage.RowStyles.Add(new RowStyle(SizeType.Percent,50));wallpaperPage.RowStyles.Add(new RowStyle(SizeType.Percent,50));
            for(int i=0;i<2;i++) {
                int index=i;
                TableLayoutPanel section=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Margin=new Padding(0,0,0,10)};
                section.RowStyles.Add(new RowStyle(SizeType.Absolute,30));section.RowStyles.Add(new RowStyle(SizeType.Percent,100));section.RowStyles.Add(new RowStyle(SizeType.Absolute,40));section.RowStyles.Add(new RowStyle(SizeType.Absolute,58));
                Button choose=ActionButton("+  Add image");choose.Name=i==0?"addWallpaperButton":"addLockScreenButton";choose.Dock=DockStyle.Fill;choose.Font=new Font("Segoe UI Semibold",12);choose.BackColor=Color.FromArgb(43,62,59);
                choose.AccessibleName=i==0?"Add wallpaper image":"Add lock screen image";
                choose.AccessibleDescription=choose.AccessibleName;
                choose.Click+=delegate {if(imageChoices.GetItemChecked(index)){EquipmentChanged(imageChoices,new ItemCheckEventArgs(index,CheckState.Checked,CheckState.Unchecked));}else imageChoices.SetItemChecked(index,true);};
                section.Controls.Add(new Label {Text=i==0?"Wallpaper":"Lock screen",Dock=DockStyle.Fill,ForeColor=Color.Gainsboro,TextAlign=ContentAlignment.MiddleLeft},0,0);
                section.Controls.Add(i==0?wallpaperPreview:lockScreenPreview,0,1);section.Controls.Add(choose,0,3);
                Panel row=new Panel {Name=i==0?"wallpaperRow":"lockScreenRow",Dock=DockStyle.Fill,Visible=false,BackColor=Surface};
                CheckBox check=new CheckBox {Name=i==0?"wallpaperCheck":"lockScreenCheck",Dock=DockStyle.Fill,AutoEllipsis=true,ForeColor=Color.Gainsboro};
                RowRemoveButton remove=new RowRemoveButton {Name=i==0?"removeWallpaper":"removeLockScreen",Dock=DockStyle.Right,Width=34,AccessibleName=i==0?"Remove wallpaper":"Remove lock screen",RowColor=delegate{return Surface;}};
                check.CheckedChanged+=delegate {if(!syncingImageRows)imageChoices.SetItemChecked(index,check.Checked);};
                remove.Click+=delegate {imageChoices.SetItemChecked(index,false);};
                row.Controls.Add(check);row.Controls.Add(remove);imageRows[i]=row;imageChecks[i]=check;section.Controls.Add(row,0,2);
                wallpaperPage.Controls.Add(section,0,i);selectionButtons.Add(choose);selectionButtons.Add(remove);
            }
            pageHost.Controls.Add(imageChoices); // hidden state list retained for the image-picker flow
            gear.Name="installerWorkspace";
            Control[] content={gear,wasps,wallpaperPage};
            string[] names={"Pickups","No More Wasps","Camera Mode"};
            string[] descriptions={"Applications","Debloat","Wallpaper"};
            string[] glyphs={"\uE896","\uE713","\uE790"};
            for(int i=0;i<content.Length;i++) {
                SurfaceCard page=new SurfaceCard {Dock=DockStyle.Fill,Margin=new Padding(12,0,0,0)};page.Controls.Add(content[i]);page.Visible=i==0;pages.Add(page);pageHost.Controls.Add(page);
                int pageIndex=i;ExpeditionNav nav=new ExpeditionNav(names[i],descriptions[i],glyphs[i]);nav.Name="navPage"+i;nav.Dock=DockStyle.Fill;nav.Selected=i==0;
                nav.Click+=delegate {foreach(Control item in pages)item.Visible=false;pages[pageIndex].Visible=true;pages[pageIndex].BringToFront();foreach(ExpeditionNav button in navigation){button.Selected=button==nav;button.Invalidate();}};
                nav.AccessibleDescription="Alt+"+(i+1)+" opens "+descriptions[i];
                navigation.Add(nav);sidebar.Controls.Add(nav,0,i);
            }
            KeyDown+=delegate(object sender,KeyEventArgs e) {
                if(e.Alt && e.KeyCode>=Keys.D1 && e.KeyCode<=Keys.D3) {navigation[(int)e.KeyCode-(int)Keys.D1].PerformClick();e.Handled=true;e.SuppressKeyPress=true;}
            };
            start.Name="startButton";start.Text="START DEBLOAT";start.Dock=DockStyle.Fill;start.Margin=new Padding(12,20,12,20);
            sidebar.Controls.Add(start,0,3);sidebar.Controls.Add(dashboard,0,4);
            TableLayoutPanel overview=new TableLayoutPanel {Name="overviewPanel",Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty};
            overview.RowStyles.Add(new RowStyle(SizeType.Percent,57));overview.RowStyles.Add(new RowStyle(SizeType.Percent,43));
            overview.Controls.Add(ActionSection("Preview",desktopPreview,null),0,0);
            overview.Controls.Add(ActionSection("Logs",detailTabs,null),0,1);detailTabs.Visible=true;
            choices.Panel1.Controls.Add(sidebar);workspaceSplit.Panel1.Controls.Add(pageHost);workspaceSplit.Panel2.Controls.Add(overview);layout.Controls.Add(choices,0,1);
            selectionButtons.Add(add);
            try { cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total"); cpuCounter.NextValue(); } catch { }
            metricsWarmup.Restart();
            if (baselinePath != null) {
                try { BaselineReading saved = BaselineStore.Load(baselinePath); if (saved != null) {beforeCpu=saved.CpuPercent;beforeRamPercent=saved.RamPercent;Append("Original BEFORE baseline loaded: "+baselinePath+" ("+saved.CapturedUtc+")");} }
                catch (Exception ex) {baselineFailed=true;Append("BEFORE baseline unavailable: "+ex.Message);}
                if (beforeRamPercent < 0 && cpuCounter == null && !baselineFailed) {baselineFailed=true;Append("BEFORE baseline unavailable: the Windows CPU performance counter could not be opened. No measurement was saved.");}
            }
            metricsTimer.Tick += delegate {RefreshMetrics();}; metricsTimer.Start(); RefreshMetrics();
            FormClosed += delegate { metricsTimer.Dispose(); if (cpuCounter != null) cpuCounter.Dispose(); };
            using (Stream data = Assembly.GetExecutingAssembly().GetManifestResourceStream("Payload.debloat-catalog.json"))
            using (StreamReader reader = new StreamReader(data)) {
                foreach (object entry in (object[])ResultChannel.Serializer().DeserializeObject(reader.ReadToEnd())) {
                    Dictionary<string, object> item = (Dictionary<string, object>)entry; string vendor = TextValue(item, "Vendor");
                    bool service = Items(item, "Services").Length > 0;
                    CleanupItem choice = new CleanupItem { Id = TextValue(item, "Id"), Label = TextValue(item, "Name"), Vendor = vendor,
                        Group = service ? "Services" : Value(item, "Setting") != null ? "Appearance" : "Apps",
                        DefaultSelected = !(Value(item, "DefaultSelected") is bool) || (bool)Value(item, "DefaultSelected") };
                    cleanupItems.Add(choice); cleanupSelection[choice.Id] = ((vendor == "Dell" || vendor == "ASUS") && (!(Value(item, "SelectWithVendor") is bool) || (bool)Value(item, "SelectWithVendor"))) || choice.DefaultSelected;
                }
            }
            RefreshCleanup();
            if (!hardwareReady) Shown += delegate {
                ThreadPool.QueueUserWorkItem(delegate {
                    HardwareIdentity detected=HardwareIdentity.Detect();
                    if (IsDisposed || Disposing) return;
                    try {BeginInvoke(new Action(delegate {if(IsDisposed)return;hardware=detected;hardwareReady=true;RefreshCleanup();if(running==null){start.Enabled=true;start.Text="START DEBLOAT";}}));} catch(InvalidOperationException) {}
                });
            };
            start.Enabled=hardwareReady;if(!hardwareReady)start.Text="Detecting hardware...";
            start.Name = "startButton";
            start.BackColor = Accent; start.ForeColor = Background; start.FlatAppearance.BorderSize = 0; start.FlatAppearance.MouseOverBackColor = Color.FromArgb(255, 212, 99); start.FlatAppearance.MouseDownBackColor = Color.FromArgb(223, 170, 38);
            foreach (string name in new string[] { "Log", "Errors" }) detailTabs.TabPages.Add(new TabPage(name) { BackColor = Surface, Padding = new Padding(12) });
            Panel live = new Panel { Dock = DockStyle.Fill, BackColor = Surface }; live.Controls.Add(log); live.Controls.Add(status);
            detailTabs.TabPages[0].Controls.Add(live); detailTabs.TabPages[1].Controls.Add(errors);
            Controls.Add(layout); Controls.Add(progress);
            start.Click += delegate { Run(); };
            FormClosing += delegate(object sender, FormClosingEventArgs e) { if (running != null) { e.Cancel = true; status.Text = "An operation is running. Wait for the result."; SetDetails(true); } };
            RefreshPreview();
        }
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private class MemoryStatus {
            public uint Length = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(MemoryStatus)), Load;
            public ulong Total, Available, TotalPage, AvailablePage, TotalVirtual, AvailableVirtual, Extended;
        }
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern bool GlobalMemoryStatusEx([System.Runtime.InteropServices.In, System.Runtime.InteropServices.Out] MemoryStatus status);
        private void RefreshMetrics() {
            MemoryStatus memory = new MemoryStatus();
            if (!GlobalMemoryStatusEx(memory)) return;
            double used = (memory.Total - memory.Available) / 1073741824.0, cpu = -1;
            try {if (cpuCounter != null) cpu = cpuCounter.NextValue();} catch { }
            if (beforeRamPercent < 0 && !baselineFailed && metricsWarmup.ElapsedMilliseconds >= 1000 && cpu >= 0 && cpu <= 100) {
                try {
                    BaselineReading saved = baselinePath == null ? new BaselineReading {CpuPercent=cpu,RamPercent=memory.Load} : BaselineStore.Capture(baselinePath,cpu,memory.Load);
                    beforeCpu=saved.CpuPercent;beforeRamPercent=saved.RamPercent;
                    if (baselinePath != null) Append("First-execution BEFORE baseline: "+baselinePath+" ("+saved.CapturedUtc+")");
                } catch (Exception ex) {baselineFailed=true;Append("BEFORE baseline could not be saved: "+ex.Message);}
            }
            if (captureAfter) {afterMemory = used; afterCpu = cpu;}
            float baselineRam = (float)beforeRamPercent;
            float finalRam = afterMemory < 0 ? -1 : (float)(afterMemory*1073741824.0/memory.Total*100);
            dashboard.Observe((float)cpu,memory.Load,(float)beforeCpu,baselineRam,(float)afterCpu,finalRam);

        }
        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e);
            try {int dark = 1, backdrop = 3; DwmSetWindowAttribute(Handle, 20, ref dark, 4); DwmSetWindowAttribute(Handle, 38, ref backdrop, 4);} catch { }
        }
        public void AddLocalInstallers(IEnumerable<string> paths) {
            foreach (string path in paths) {
                string file = Path.GetFullPath(path), extension = Path.GetExtension(file).ToLowerInvariant();
                if (!File.Exists(file) || Array.IndexOf(new string[] {".exe", ".msi", ".msix", ".appx", ".msixbundle", ".appxbundle", ".reg"}, extension) < 0)
                    throw new InvalidDataException("Choose an existing application installer.");
                bool duplicate=false;foreach(CleanupItem existing in equipment.Items)if(string.Equals(existing.InstallerPath,file,StringComparison.OrdinalIgnoreCase))duplicate=true;
                if(!duplicate)equipment.Items.Add(new CleanupItem {Id="LocalInstaller",Label=Path.GetFileName(file),InstallerPath=file},true);
            }
            RefreshPreview();
        }
        public void RemoveLocalInstaller(string path) {
            if(running!=null || string.IsNullOrEmpty(path))return;
            for(int i=equipment.Items.Count-1;i>=0;i--)if(string.Equals(((CleanupItem)equipment.Items[i]).InstallerPath,path,StringComparison.OrdinalIgnoreCase))equipment.Items.RemoveAt(i);
            equipment.SyncRemoveButtons();RefreshPreview();
        }
        private string BrowseImage(bool lockScreen)
        {
            using (OpenFileDialog picker = new OpenFileDialog { Title = lockScreen ? "Choose lock-screen image" : "Choose wallpaper",
                Filter = "Images (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp", CheckFileExists = true, Multiselect = false })
                return picker.ShowDialog(this) == DialogResult.OK ? picker.FileName : null;
        }
        private void EquipmentChanged(object sender, ItemCheckEventArgs e)
        {
            if(sender==equipment && ((CleanupItem)equipment.Items[e.Index]).InstallerPath!=null) {e.NewValue=CheckState.Checked;return;}
            if (syncingImages) return;
            CleanupItem item = (CleanupItem)((ChoiceList)sender).Items[e.Index];
            if (item.Id == "Wallpaper" || item.Id == "LockScreen") {
                if (e.NewValue == CheckState.Checked) {
                    string path = ImagePicker(item.Id == "LockScreen");
                    if (string.IsNullOrEmpty(path)) { e.NewValue = CheckState.Unchecked; return; }
                    try {
                        using (Image image = Image.FromFile(path)) if (image.Width < 1 || image.Height < 1 || (long)image.Width * image.Height > 100000000)
                            throw new InvalidDataException("Choose an image up to 100 megapixels.");
                        if (item.Id == "Wallpaper") {
                            wallpaperPath = path;
                            if (ConfirmLockScreen()) { lockScreenPath = path; SetImageCheck(5, true); }
                        } else lockScreenPath = path;
                    } catch (Exception error) {
                        e.NewValue = CheckState.Unchecked;
                        MessageBox.Show(this, error.Message, "Cannot open image", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                } else if (item.Id == "Wallpaper") {

                    wallpaperPath = "";
                } else lockScreenPath = "";
            }
            if (sender == equipment) RefreshPreview(e.Index, e.NewValue); else RefreshPreview();
        }
        private void SetImageCheck(int index, bool check)
        {
            syncingImages = true;
            try { imageChoices.SetItemChecked(index - 4, check); } finally { syncingImages = false; }
        }
        public void SetImageSelections(string wallpaper, string lockScreen)
        {
            wallpaperPath = wallpaper ?? ""; lockScreenPath = lockScreen ?? "";
            SetImageCheck(4, wallpaperPath != ""); SetImageCheck(5, lockScreenPath != ""); RefreshPreview();
        }
        public void SelectAllGear(bool selected)
        {
            for (int i = 0; i < equipment.Items.Count; i++) if (((CleanupItem)equipment.Items[i]).InstallerPath==null && equipment.GetItemChecked(i) != selected) equipment.SetItemChecked(i, selected);
            RefreshPreview();
        }
        public void SelectAllCleanup(bool selected)
        {
            foreach (CleanupSection section in sections) for (int i = 0; i < section.List.Items.Count; i++) section.List.SetItemChecked(i, selected);
            RefreshPreview();
        }
        public void SetCleanupChecked(string id, bool selected)
        {
            foreach (CleanupSection section in sections) for (int i = 0; i < section.List.Items.Count; i++)
                if (((CleanupItem)section.List.Items[i]).Id == id) { section.List.SetItemChecked(i, selected); return; }
            throw new ArgumentException("Cleanup action is not available for the selected device: " + id);
        }
        public int VisibleCleanupCount { get { int count = 0; foreach (CleanupSection section in sections) count += section.List.Items.Count; return count; } }
        public void SetCleanupSectionExpanded(string name, bool expanded)
        {
            foreach (CleanupSection section in sections) if (section.Name == "group" + name) { section.SetExpanded(expanded); return; }
            throw new ArgumentException("Unknown cleanup section.");
        }
        private bool IsAvailable(CleanupItem item)
        {
            return item.Vendor != "Dell" && item.Vendor != "ASUS" || hardwareReady && item.Vendor == hardware.Vendor;
        }
        private void RefreshCleanup()
        {
            refreshingCleanup = true;
            try {
                foreach (CleanupSection section in sections) {
                    section.List.BeginUpdate(); section.List.Items.Clear();
                    foreach (CleanupItem item in cleanupItems) if (IsAvailable(item) && section.Name == "group" + item.Group) section.List.Items.Add(item, cleanupSelection[item.Id]);
                    section.List.EndUpdate(); section.Visible = section.List.Items.Count > 0; section.SetExpanded(section.Expanded);
                }
            } finally { refreshingCleanup = false; }
            SizeSections(); RefreshPreview();
        }
        private void SizeSections() { foreach (CleanupSection section in sections) section.Width = Math.Max(60, cleanupHost.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 2); }
        private void RefreshPreview() { RefreshPreview(-1, CheckState.Unchecked); }
        private void RefreshPreview(int pendingIndex, CheckState pendingState)
        {
            List<string> apps = new List<string>(); bool translucent = false;
            for (int i = 0; i < equipment.Items.Count; i++) if (i == pendingIndex ? pendingState == CheckState.Checked : equipment.GetItemChecked(i)) {
                CleanupItem item = (CleanupItem)equipment.Items[i]; apps.Add(item.Id == "Office" ? "Microsoft 365" : item.Label);
                if(item.InstallerPath!=null)desktopPreview.IconFiles[item.Label]=item.InstallerPath;
                if (item.Id == "TranslucentTB") translucent = true;
            }
            desktopPreview.Translucent = translucent;
            bool emptyTaskbar; desktopPreview.EmptyTaskbar = cleanupSelection.TryGetValue("EmptyTaskbar", out emptyTaskbar) && emptyTaskbar;
            bool hideIcons; desktopPreview.DesktopIcons = !cleanupSelection.TryGetValue("DesktopIcons", out hideIcons) || !hideIcons;
            bool moss; desktopPreview.Moss = cleanupSelection.TryGetValue("BackgroundMoss", out moss) && moss;
            desktopPreview.UpdateDesktop(wallpaperPath, apps.ToArray());
            wallpaperPreview.UpdateDesktop(wallpaperPath,new string[0]);lockScreenPreview.UpdateDesktop(lockScreenPath,new string[0]);
            syncingImageRows=true;
            try {for(int i=0;i<2;i++)if(imageChecks[i]!=null){string path=i==0?wallpaperPath:lockScreenPath;imageRows[i].Visible=path!="";imageChecks[i].Text=Path.GetFileName(path);imageChecks[i].Checked=path!="";}}
            finally {syncingImageRows=false;}
        }
        private void SetDetails(bool show)
        {
            detailTabs.Visible = true;
        }
        private static Button ActionButton(string text)
        {
            Button button = new Button { Text = text, FlatStyle = FlatStyle.Flat, Width = 124, Height = 40,
                Font = new Font("Segoe UI Semibold", 10), BackColor = Surface, ForeColor = Color.Gainsboro, Margin = Padding.Empty, Cursor = Cursors.Hand };
            button.FlatAppearance.BorderSize=0; button.FlatAppearance.BorderColor = Color.FromArgb(59, 72, 81); button.FlatAppearance.MouseOverBackColor = Color.FromArgb(45, 57, 65); return button;
        }
        private Control SelectionRow(string name, Action select, Action clear)
        {
            Button all = ActionButton("\u2713  Select all"), none = ActionButton("\u00d7  Clear all"); all.Name = name + "SelectAll"; none.Name = name + "ClearAll";
            foreach (Button button in new Button[] { all, none }) { button.Width = 112; button.Height = 30; button.Font = new Font("Segoe UI", 9); button.FlatAppearance.BorderSize = 0; button.ForeColor = Color.FromArgb(169, 186, 198); selectionButtons.Add(button); }
            all.Click += delegate { select(); }; none.Click += delegate { clear(); }; return Row(all, none);
        }
        private static FlowLayoutPanel Row(params Control[] controls)
        {
            FlowLayoutPanel panel = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = Padding.Empty, BackColor = Surface };
            panel.Controls.AddRange(controls); return panel;
        }
        private static Button CreateHelpButton(string name, string title, string guidance)
        {
            Button button = ActionButton("?"); button.Name = name; button.AccessibleName = title + " help"; button.AccessibleDescription = guidance;
            button.Size = new Size(26, 26); button.ForeColor = Color.FromArgb(139, 155, 166); button.FlatAppearance.BorderSize = 0;
            button.Click += delegate { MessageBox.Show(button.FindForm(), guidance, title, MessageBoxButtons.OK, MessageBoxIcon.Information); }; return button;
        }
        private static Control ActionSection(string title, Control content, string note)
        {
            SurfaceCard card = new SurfaceCard { Dock = DockStyle.Fill, Margin = new Padding(12, 0, 0, 0) };
            TableLayoutPanel inside = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Surface, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
            inside.RowStyles.Add(new RowStyle(SizeType.Absolute, 47)); inside.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            TableLayoutPanel heading = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Surface, ColumnCount = 2, Margin = Padding.Empty };
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); heading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 28));
            heading.Controls.Add(new Label { Text = title, AutoSize = true, ForeColor = Color.FromArgb(222, 230, 235), Font = new Font("Segoe UI Semibold", 10), Margin = new Padding(0, 4, 0, 0) });
            if (note != null) heading.Controls.Add(CreateHelpButton(title == "EQUIP GEAR" ? "gearHelp" : "waspsHelp", title, note));
            inside.Controls.Add(heading); inside.Controls.Add(content); card.Controls.Add(inside); return card;
        }
        private static Control ActionRow(Control left, Control right)
        {
            TableLayoutPanel row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0, 16, 14, 0) };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            left.Anchor = AnchorStyles.Left; right.Anchor = AnchorStyles.Right; row.Controls.Add(left, 0, 0); row.Controls.Add(right, 1, 0); return row;
        }
        private void Append(string text)
        {
            if (text == null || IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action<string>(Append), text); return; }
            if (text.StartsWith("TINNOS_EVENT:", StringComparison.Ordinal)) {
                try { ApplyEvent(Encoding.UTF8.GetString(Convert.FromBase64String(text.Substring("TINNOS_EVENT:".Length)))); }
                catch (Exception error) { DisplayError("TNO-904", error.Message); }
                return;
            }
            if (text.StartsWith(ResultChannel.Prefix, StringComparison.Ordinal)) {
                try { ApplyResult(ResultChannel.Decode(text)); }
                catch (Exception error) { DisplayError("TNO-904", error.Message); }
                return;
            }
            log.AppendText(text + Environment.NewLine);
        }
        private void Busy(bool busy)
        {
            foreach (Control item in new Control[] { pageHost, equipment, cleanupHost, start }) item.Enabled = !busy;
            foreach (Button button in selectionButtons) button.Enabled = !busy;
            progress.Visible = busy;
            start.Enabled = !busy && hardwareReady;
            progress.Style = busy ? ProgressBarStyle.Marquee : ProgressBarStyle.Blocks;
        }
        public string SelectedConfiguration()
        {
            List<string> install = new List<string>(), remove = new List<string>();
            foreach (CleanupItem item in equipment.CheckedItems) if (item.InstallerPath==null && item.Id != "Wallpaper" && item.Id != "LockScreen") install.Add(item.Id);
            foreach (CleanupItem item in cleanupItems) if (IsAvailable(item) && cleanupSelection[item.Id]) remove.Add(item.Id);
            Dictionary<string, object> config = new Dictionary<string, object> {
                { "LicenseEdition", "Business" }, { "Architecture", "64" }, { "Languages", new string[] { "pt-br" } }, { "Channel", "Current" },
                { "InstallItems", install.ToArray() }, { "RemoveItems", remove.ToArray() }
            };
            List<string> files = new List<string>();foreach(CleanupItem item in equipment.CheckedItems)if(item.InstallerPath!=null)files.Add(item.InstallerPath);
            config.Add("LocalInstallers", files.ToArray()); config.Add("PinInstalledApps", pinApps.Checked && (install.Count > 0 || files.Exists(delegate(string path){return !string.Equals(Path.GetExtension(path),".reg",StringComparison.OrdinalIgnoreCase);})));
            if (wallpaperPath != "") config.Add("WallpaperPath", wallpaperPath);
            if (lockScreenPath != "") config.Add("LockScreenPath", lockScreenPath);
            return ResultChannel.Serializer().Serialize(config);
        }
        private bool HasSelectedCleanup() { foreach (CleanupItem item in cleanupItems) if (IsAvailable(item) && cleanupSelection[item.Id]) return true; return false; }
        private void Run()
        {
            if (running != null || !hardwareReady) return;
            try
            {
                if (equipment.CheckedItems.Count == 0 && !HasSelectedCleanup() && wallpaperPath == "" && lockScreenPath == "") {
                    status.Text = "Nothing selected. Mark the actions you want to execute.";
                    Append(status.Text); SetDetails(true); return;
                }
                if(ConfirmRun!=null && !ConfirmRun())return;
                if (baselinePath != null && beforeRamPercent < 0 && !baselineFailed) {
                    RefreshMetrics();
                    if (beforeRamPercent < 0 && !baselineFailed) {status.Text="Measuring the original CPU/RAM baseline. Wait a few seconds before starting.";Append(status.Text);return;}
                }
                afterMemory = -1; afterCpu = -1; RefreshMetrics();
                string config = SelectedConfiguration();
                directory = Payload.Extract(); output = Path.Combine(directory, "Work");
                string configPath = Path.Combine(directory, "config.json");
                File.WriteAllText(configPath, config, new UTF8Encoding(false));
                receivedResult = false; completionNotified = false; restartRequired = false; resultStatus = ""; primaryCode = ""; log.Clear(); errors.Clear(); displayedIssues.Clear(); detailTabs.TabPages[1].Text = "Errors";
                if (baselinePath != null) Append(beforeRamPercent >= 0 ? "BEFORE uses the original measurement saved in "+baselinePath : "BEFORE baseline is unavailable. No valid persistent measurement could be loaded or saved; check the baseline file and Windows CPU counter.");
                Append("Starting. Results remain in memory. Working files: " + output);
                running = new Process { StartInfo = Payload.Command(directory, configPath, "Deploy", output), EnableRaisingEvents = true };
                running.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e) { Append(e.Data); };
                running.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e) { Append(e.Data); };
                Process child = running;
                child.Exited += delegate { ThreadPool.QueueUserWorkItem(delegate {
                    child.WaitForExit(); BeginInvoke(new Action(delegate { Finish(child); }));
                }); };
                Busy(true); SetDetails(true); detailTabs.SelectedIndex = 0; status.Text = "Starting inventory...";
                running.Start(); running.BeginOutputReadLine(); running.BeginErrorReadLine();
            }
            catch (Exception error) {
                DisplayError("TNO-901", error.Message);
                if (running != null) { running.Dispose(); running = null; }
                Busy(false); CompleteRun(-1);
            }
        }
        private void Finish(Process child)
        {
            if (running != child) return;
            int code = child.ExitCode; Append("Exit code: " + code);
            if (!receivedResult) {
                if (primaryCode == "") {
                    bool blocked = log.Text.IndexOf("PSSecurityException", StringComparison.OrdinalIgnoreCase) >= 0 || log.Text.IndexOf("UnauthorizedAccess", StringComparison.OrdinalIgnoreCase) >= 0;
                    DisplayError(blocked ? "TNO-902" : "TNO-903", "Worker exit code: " + code + ". Review the Log tab.");
                }
            } else status.Text = (primaryCode == "" ? "" : "[" + primaryCode + "] ") + (code == 0 ? "Complete. View Details."
                : code == 2 ? "Finished with issues. See Errors and retry failed tasks."
                : code == 3010 ? "Action needed. View Details." : "Check failed. View Details.");
            child.Dispose(); running = null;
            Busy(false); captureAfter = true;
            try { RefreshMetrics(); } finally { captureAfter = false; SetDetails(true); CompleteRun(code); }
        }
        public void CompleteRun(int code)
        {
            if (completionNotified) return;
            completionNotified = true;
            bool success = receivedResult && code == 0 && (resultStatus == "Complete" || resultStatus == "Planned");
            bool pending = receivedResult && (resultStatus == "Pending" || code == 3010);
            string message = success ? "The selected tasks have finished successfully."
                : pending ? "The run has finished with actions still pending. Review Details before retrying."
                : "The run has finished with errors or incomplete tasks. Review the Errors tab and retry the failed tasks.";
            if (!receivedResult) message += Environment.NewLine + "The worker did not return a valid final report (exit code " + code + ").";
            if (restartRequired || code == 3010) message += Environment.NewLine + "Restart Windows or sign out and back in to apply shell/profile changes. No restart was performed automatically.";
            message += Environment.NewLine + "Details and the activity log remain available in this window.";
            status.Text = success ? "Run complete." : pending ? "Run finished - action needed." : "Run finished with issues.";
            Append(message); SetDetails(true);
            if (NotifyCompletion != null) NotifyCompletion(message,success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        private void DisplayError(string code, string message)
        {
            primaryCode = code; errors.AppendText(ResultChannel.ErrorText(code, message) + Environment.NewLine + Environment.NewLine);
            status.Text = "[" + code + "] View Details."; SetDetails(true); detailTabs.SelectedIndex = 1;
        }
        private void ShowIssue(Dictionary<string, object> issue)
        {
            string key = TextValue(issue, "Code") + "|" + TextValue(issue, "Stage") + "|" + TextValue(issue, "Message") + "|" + TextValue(issue, "Severity");
            if (!displayedIssues.Add(key)) return;
            string code = TextValue(issue, "Code"), severity = TextValue(issue, "Severity");
            if (primaryCode == "" && severity != "Warning") primaryCode = code;
            string text = "[" + code + "] " + TextValue(issue, "Title") + " (" + severity + ")" + Environment.NewLine
                + TextValue(issue, "Stage") + ": " + TextValue(issue, "Message") + Environment.NewLine
                + "Next step: " + TextValue(issue, "Action") + Environment.NewLine
                + (Value(issue, "NativeCode") == null ? "" : "Native exit code: " + TextValue(issue, "NativeCode") + Environment.NewLine);
            errors.AppendText(text + Environment.NewLine);
            log.AppendText(text + Environment.NewLine);
            detailTabs.TabPages[1].Text = "Errors (" + displayedIssues.Count + ")";
        }
        public void ApplyEvent(string json)
        {
            Dictionary<string, object> entry = ResultChannel.Serializer().DeserializeObject(json) as Dictionary<string, object>;
            if (entry == null || Value(entry, "Kind") == null) throw new InvalidDataException("Invalid live event.");
            string kind = TextValue(entry, "Kind"), task = TextValue(entry, "Task"), message = TextValue(entry, "Message");
            status.Text = task + ": " + message;
            if (kind == "Issue") {
                Dictionary<string, object> issue = Value(entry, "Issue") as Dictionary<string, object>;
                if (issue == null) throw new InvalidDataException("Live issue has no error details.");
                ShowIssue(issue);
            } else log.AppendText("[" + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "] "
                + (kind == "Success" ? "OK - " : "") + task + ": " + message + Environment.NewLine);
        }
        private static object Value(Dictionary<string, object> map, string key)
        {
            object value; return map != null && map.TryGetValue(key, out value) ? value : null;
        }
        private static string TextValue(Dictionary<string, object> map, string key) { return Convert.ToString(Value(map, key)); }
        private static object[] Items(Dictionary<string, object> map, string key) { return Value(map, key) as object[] ?? new object[0]; }
        public void ApplyResult(string json)
        {
            Dictionary<string, object> report = ResultChannel.Serializer().DeserializeObject(json) as Dictionary<string, object>;
            if (report == null || Value(report, "Status") == null) throw new InvalidDataException("Worker result has no status.");
            resultStatus = TextValue(report,"Status");
            restartRequired = Value(report,"RebootRequired") is bool && (bool)Value(report,"RebootRequired");
            log.AppendText(Environment.NewLine + "Run finished: " + TextValue(report, "Status") + Environment.NewLine);
            Dictionary<string, object> restore = Value(report, "RestorePoint") as Dictionary<string, object>;
            if (restore != null) log.AppendText("Restore point: " + TextValue(restore, "Status") + Environment.NewLine);
            Dictionary<string, object> activation = Value(report, "Activation") as Dictionary<string, object>;
            if (activation != null) log.AppendText("Office activation: " + TextValue(activation, "Status") + ". " + TextValue(activation, "Reason") + Environment.NewLine);
            foreach (object item in Items(report, "Applications")) {
                Dictionary<string, object> app = item as Dictionary<string, object>;
                log.AppendText(TextValue(app, "Name") + ": " + TextValue(app, "Status") + Environment.NewLine);
            }
            foreach (object item in Items(report, "Checks")) {
                Dictionary<string, object> check = item as Dictionary<string, object>;
                bool pass = Value(check, "Pass") is bool && (bool)Value(check, "Pass");
                bool required = !(Value(check, "Required") is bool) || (bool)Value(check, "Required");
                object evidence = Value(check, "Detail");
                if (required || !pass && TextValue(report, "Status") != "Complete")
                    log.AppendText("Verify " + TextValue(check, "Name") + ": " + (pass ? "Passed" : required ? "Failed" : "Not verified")
                        + (pass || evidence == null ? "" : ". " + ResultChannel.Serializer().Serialize(evidence)) + Environment.NewLine);
            }
            foreach (string severity in new string[] { "Error", "Pending", "Warning" })
                foreach (object item in Items(report, "Issues")) {
                    Dictionary<string, object> issue = item as Dictionary<string, object>;
                    if (TextValue(issue, "Severity") != severity) continue;
                    ShowIssue(issue);
                }
            foreach (object note in Items(report, "Notes")) log.AppendText(Convert.ToString(note) + Environment.NewLine);
            receivedResult = true; SetDetails(true); detailTabs.SelectedIndex = primaryCode == "" ? 0 : 1;
        }
    }
}
