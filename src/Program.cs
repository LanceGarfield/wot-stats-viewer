using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Cache;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace WotBanMonitor
{
    public sealed class ScanResult
    {
        public List<BattleRecord> Records = new List<BattleRecord>();
        public List<string> Errors = new List<string>();
    }

    public static class Program
    {
        public static string LogPath = "";
        public static bool Diag = false;
        public static bool MockStats = false;
        public static bool MockOuj = false;

        public static void DiagLog(string message)
        {
            if (!Diag) return;
            try
            {
                string dir = Path.GetDirectoryName(Application.ExecutablePath);
                File.AppendAllText(Path.Combine(dir, "diag.log"),
                    DateTime.Now.ToString("HH:mm:ss.fff") + " " + message + "\r\n", Encoding.UTF8);
            }
            catch { }
        }

        public static void NetLog(string message)
        {
            try
            {
                string dir = Path.GetDirectoryName(Application.ExecutablePath);
                if (string.IsNullOrEmpty(dir)) dir = Path.GetTempPath();
                string path = Path.Combine(dir, "net.log");
                FileInfo fi = new FileInfo(path);
                if (fi.Exists && fi.Length > 262144) File.Delete(path);
                File.AppendAllText(path, DateTime.Now.ToString("HH:mm:ss.fff") + " " + message + "\r\n", Encoding.UTF8);
            }
            catch { }
        }

        public static void Log(string message)
        {
            try
            {
                if (string.IsNullOrEmpty(LogPath))
                {
                    string dir = Path.GetDirectoryName(Application.ExecutablePath);
                    if (string.IsNullOrEmpty(dir)) dir = Path.GetTempPath();
                    LogPath = Path.Combine(dir, "error.log");
                }
                File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss.fff") + " " + message + "\r\n", Encoding.UTF8);
            }
            catch { }
        }

        public static string DataDirNote = "";
        private static string _dataDirCache;

        /// <summary>固定的用户数据/日志目录：优先 %LOCALAPPDATA%\WOTBanMonitor，不可写时依次降级。</summary>
        public static string DataDir()
        {
            if (!string.IsNullOrEmpty(_dataDirCache)) return _dataDirCache;
            List<string> candidates = new List<string>();
            try
            {
                string lap = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (!string.IsNullOrEmpty(lap)) candidates.Add(Path.Combine(lap, "WOTBanMonitor"));
            }
            catch { }
            try
            {
                string ap = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                if (!string.IsNullOrEmpty(ap)) candidates.Add(Path.Combine(ap, "WOTBanMonitor"));
            }
            catch { }
            try
            {
                string ed = Path.GetDirectoryName(Application.ExecutablePath);
                if (!string.IsNullOrEmpty(ed)) candidates.Add(Path.Combine(ed, "WOTBanMonitor_data"));
            }
            catch { }
            int index = 0;
            foreach (string d in candidates)
            {
                try
                {
                    Directory.CreateDirectory(d);
                    string probe = Path.Combine(d, ".write_test");
                    File.WriteAllText(probe, "1");
                    File.Delete(probe);
                    _dataDirCache = d;
                    if (index > 0) DataDirNote = "首选目录不可写，已改用 " + d;
                    return d;
                }
                catch (Exception ex)
                {
                    if (index == 0) DataDirNote = d + " -> " + ex.Message;
                }
                index++;
            }
            try { _dataDirCache = Path.GetDirectoryName(Application.ExecutablePath); }
            catch { _dataDirCache = Path.GetTempPath(); }
            return _dataDirCache;
        }

        /// <summary>打开数据/日志目录。</summary>
        public static void OpenLogFolder()
        {
            try { Process.Start(new ProcessStartInfo(DataDir()) { UseShellExecute = true }); }
            catch { }
        }

        /// <summary>导出诊断包（日志/配置/环境信息）到桌面，返回 ZIP 路径。</summary>
        public static string ExportDiagnostics()
        {
            string dataDir = DataDir();
            string exeDir = "";
            try { exeDir = Path.GetDirectoryName(Application.ExecutablePath); } catch { }
            string name = "WOT战绩查询器_诊断_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".zip";
            string desktop = "";
            try { desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } catch { }
            string path = string.IsNullOrEmpty(desktop) ? Path.Combine(dataDir, name) : Path.Combine(desktop, name);
            try { WriteDiagnosticZip(path, dataDir, exeDir); }
            catch
            {
                path = Path.Combine(dataDir, name);
                WriteDiagnosticZip(path, dataDir, exeDir);
            }
            return path;
        }

        private static void WriteDiagnosticZip(string path, string dataDir, string exeDir)
        {
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                string[] names = new string[] { "run.log", "net.log", "error.log", "parse_errors.log", "config.ini" };
                foreach (string n in names)
                {
                    AddDiagnosticFile(zip, Path.Combine(dataDir, n), n);
                    if (!string.IsNullOrEmpty(exeDir) && !string.Equals(exeDir, dataDir, StringComparison.OrdinalIgnoreCase))
                        AddDiagnosticFile(zip, Path.Combine(exeDir, n), "exe目录_" + n);
                }
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("WOT战绩查询器 诊断信息");
                sb.AppendLine("时间: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                sb.AppendLine("程序版本: 7.9");
                sb.AppendLine("exe路径: " + Application.ExecutablePath);
                sb.AppendLine("数据目录: " + dataDir);
                try { sb.AppendLine("操作系统: " + Environment.OSVersion + " / " + (IntPtr.Size * 8) + " 位"); } catch { }
                ZipArchiveEntry de = zip.CreateEntry("诊断信息.txt", CompressionLevel.Optimal);
                using (Stream s = de.Open())
                {
                    byte[] b = new UTF8Encoding(false).GetBytes(sb.ToString());
                    s.Write(b, 0, b.Length);
                }
            }
        }
        private static void AddDiagnosticFile(ZipArchive zip, string path, string entryName)
        {
            try
            {
                if (!File.Exists(path)) return;
                FileInfo fi = new FileInfo(path);
                if (fi.Length > 4 * 1024 * 1024) return;
                byte[] bytes = File.ReadAllBytes(path);
                ZipArchiveEntry e = zip.CreateEntry(entryName, CompressionLevel.Optimal);
                using (Stream s = e.Open()) s.Write(bytes, 0, bytes.Length);
            }
            catch { }
        }
        /// <summary>给子窗口加上 ESC 关闭支持。</summary>
        public static void EnableEscClose(Form f)
        {
            if (f == null) return;
            try
            {
                f.KeyPreview = true;
                f.KeyDown += delegate(object s, KeyEventArgs e)
                {
                    if (e.KeyCode == Keys.Escape)
                    {
                        e.Handled = true;
                        try { f.Close(); } catch { }
                    }
                };
            }
            catch { }
        }
        private static void WriteLogTo(string path, string line)
        {
            try
            {
                try { FileInfo fi = new FileInfo(path); if (fi.Exists && fi.Length > 2097152) File.Delete(path); } catch { }
                File.AppendAllText(path, line, new UTF8Encoding(false));
            }
            catch { }
        }

        /// <summary>始终写运行的诊断日志（固定数据目录 + exe 目录各一份），用于排查官网查询/封禁更新问题。</summary>
        public static void RunLog(string message)
        {
            try
            {
                string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + message + "\r\n";
                WriteLogTo(Path.Combine(DataDir(), "run.log"), line);
                try
                {
                    string dir = Path.GetDirectoryName(Application.ExecutablePath);
                    if (!string.IsNullOrEmpty(dir) && !string.Equals(dir, DataDir(), StringComparison.OrdinalIgnoreCase))
                        WriteLogTo(Path.Combine(dir, "run.log"), line);
                }
                catch { }
            }
            catch { }
        }

        [STAThread]
        public static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try { Theme.Init(); } catch { }
            try
            {
                if (Environment.GetEnvironmentVariable("WOTBM_TEST_XLSX") == "1")
                {
                    List<string[]> testRows = new List<string[]>();
                    testRows.Add(new string[] { "序号", "昵称", "军团", "偶游效率", "封禁原因" });
                    testRows.Add(new string[] { "1", "测试玩家A", "石之门", "1766", "违规使用脚本" });
                    testRows.Add(new string[] { "2", "测试<玩家&B>", "", "", "违规使用插件" });
                    XlsxWriter.Write(Path.Combine(DataDir(), "test.xlsx"), "封禁名单", testRows);
                }
            }
            catch { }            RunLog("=== start ver=8.55 exe=" + Application.ExecutablePath + " cwd=" + Environment.CurrentDirectory + " dataDir=" + DataDir() + " dataDirNote=" + DataDirNote);
            try { VehicleNames.Load(); } catch { }
            try { Diag = Environment.GetEnvironmentVariable("WOTBM_DIAG") == "1"; } catch { }
            try { MockStats = Environment.GetEnvironmentVariable("WOTBM_MOCK_STATS") == "1"; } catch { }
            try { MockOuj = Environment.GetEnvironmentVariable("WOTBM_MOCK_OUJ") == "1"; } catch { }
            OujPowerService.NetLog = NetLog;
            OfficialPrefetch.Log = NetLog;
            BanUpdater.Log = delegate(string m) { NetLog(m); RunLog("BAN " + m); };
            OujPowerService.Mock = MockOuj;
            try { OujPowerService.CooldownFile = Path.Combine(DataDir(), "ouj_cooldown.txt"); } catch { }
            try { OujPowerService.CacheFile = Path.Combine(DataDir(), "ouj_cache.txt"); } catch { }
            try
{
                OujHtmlCache.CacheFile = Path.Combine(DataDir(), "ouj_html_cache.txt");
                OujHtmlCache.Log = NetLog;
} catch { }
            try
{
                VehicleInfoService.CacheFile = Path.Combine(DataDir(), "vehicle_info.tsv");
                VehicleInfoService.Log = NetLog;
                VehicleInfoService.EnsureLoaded();
} catch { }
            try { PlayerClanService.CacheFile = Path.Combine(DataDir(), "player_clans.txt"); } catch { }
            try { BanUpdater.DataDir = DataDir(); } catch { }
            try { OujPowerService.EnableIe11Mode(); } catch { }
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11;
                ServicePointManager.Expect100Continue = false;
                ServicePointManager.DefaultConnectionLimit = 8;
            }
            catch { }
            Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e) { ShowFatal(e.Exception); };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { ShowFatal(e.ExceptionObject as Exception); };
            try
            {
                Application.Run(new MainForm());
            }
            catch (Exception ex)
            {
                ShowFatal(ex);
            }
        }

        private static void ShowFatal(Exception ex)
        {
            Log("fatal: " + (ex == null ? "null" : ex.ToString()));
            RunLog("FATAL: " + (ex == null ? "null" : ex.ToString()));
            try
            {
                MessageBox.Show("程序发生异常：\r\n\r\n" + (ex == null ? "未知错误" : ex.ToString()),
                    "WOT战绩查询器", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch { }
        }
    }

    public sealed class MainForm : Form
    {
        private readonly string _exeDir;
        private readonly string _configPath;
        private readonly BanDatabase _bans = new BanDatabase();
        private readonly List<BattleRecord> _all = new List<BattleRecord>();
        private readonly Dictionary<string, string> _clanByNick = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Dictionary<string, ClanMember>> _clanMembers = new Dictionary<string, Dictionary<string, ClanMember>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, double> _powerSum = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _powerCount = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private List<BattleRecord> _view = new List<BattleRecord>();

        private string _replayDir = "";
        private bool _scanning;
        private BackgroundWorker _worker;
        private readonly Dictionary<string, long> _knownReplayFiles = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        private System.Windows.Forms.Timer _replayWatchTimer;
        private DateTime _lastAutoReplayCheckUtc = DateTime.MinValue;
        private bool _replayRefreshRunning;
        private bool _accountBackfillRunning;
        private readonly object _accountCacheLock = new object();
        private FlatButton _btnRefreshReplays;
        private int _uniqueBanned;
        private readonly Dictionary<string, string> _accountByNick = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private SidePanel _sidebar;
        private NavButton _navScan;
        private NavButton _navPickDir;
        private NavButton _navBoxPreview;
        private NavButton _navTeamPower;
        private NavButton _navTankEncounter;
        private NavButton[] _navs;
        private NavButton _navImport;
        private NavButton _navBan;
        private NavButton _navOpenBan;
        private NavButton _navBanStats;
        private NavButton _navAccount;
        private NavButton _navLookup;
        private NavButton _navInfo;

        private SearchBox _search;
        private ChipFilter _chipHits;
        private ChipFilter _chipAll;
        private ChipFilter _chipToday;
        private ChipFilter _chipWeek;
        private bool _updatingChips;
        private StatsTop _stats;

        private CardPanel _battleCard;
        private SectionHeader _battleHeader;
        private BattleList _battleList;

        private CardPanel _teamCardA;
        private SectionHeader _teamHeaderA;
        private TeamList _teamListA;
        private CardPanel _teamCardB;
        private SectionHeader _teamHeaderB;
        private TeamList _teamListB;

        private CardPanel _bottomCard;
        private CoverBox _cover;
        private InfoText _bottomInfo;
        private FlatButton _btnCopy;
        private FlatButton _btnExportCsv;
        private PlayerTipForm _playerTip;
        private PlayerEntry _playerTipFor;
        private int _teamABan, _teamBBan;
        private List<PlayerEntry> _friendly = new List<PlayerEntry>();
        private List<PlayerEntry> _enemy = new List<PlayerEntry>();
        private NotifyIcon _tray;
        private bool _banChecking;
        private int _teamPowerToken;
        private int _teamPowerPending;
        private bool _startupPriority = true;
        private List<PlayerEntry> _pendingFriendly;
        private List<PlayerEntry> _pendingEnemy;
        private System.Windows.Forms.Timer _teamDelayTimer;

        public MainForm()
        {
            _exeDir = Path.GetDirectoryName(Application.ExecutablePath);
            string dataDir = Program.DataDir();
            _configPath = Path.Combine(dataDir, "config.ini");
            try { if (!File.Exists(_configPath) && File.Exists(Path.Combine(_exeDir, "config.ini"))) File.Copy(Path.Combine(_exeDir, "config.ini"), _configPath, true); } catch { }
            _bans.UserStorePath = Path.Combine(dataDir, "user_bans.tsv");
            _bans.BulkStorePath = Path.Combine(dataDir, "bans_import.tsv");
            try { if (!File.Exists(_bans.UserStorePath) && File.Exists(Path.Combine(_exeDir, "user_bans.tsv"))) File.Copy(Path.Combine(_exeDir, "user_bans.tsv"), _bans.UserStorePath, true); } catch { }
            try { if (!File.Exists(_bans.BulkStorePath) && File.Exists(Path.Combine(_exeDir, "bans_import.tsv"))) File.Copy(Path.Combine(_exeDir, "bans_import.tsv"), _bans.BulkStorePath, true); } catch { }

            BuildUi();
            SetupTrayIcon();
            LoadConfig();

            try { _bans.Load(); }
            catch (Exception ex)
            {
                DarkMessageBox.Show(this, "封号库加载失败：" + ex.Message, "错误");
            }

            UpdateStats();
            UpdateBottomInfo(null);
            // 封禁名单改为手动更新（启动不再自动请求官网）
            SetSidebarStatus("封号库最新：" + (_bans.LatestDay ?? ""), false);
            Program.RunLog(string.Format("ready ver=8.55 client={0}x{1} bans={2} latest={3}", ClientSize.Width, ClientSize.Height, _bans.Count, _bans.LatestDay));
            Program.DiagLog(string.Format("ready client={0}x{1} scale={2:0.00} bans={3} vehicles={4}",
                ClientSize.Width, ClientSize.Height, Theme.Scale, _bans.Count, VehicleNames.Count));
            Shown += delegate { OnShown(); };
            FormClosing += delegate { SaveConfig(); };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.DarkTitleBar(this);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Rectangle r = ClientRectangle;
            if (r.Width <= 0 || r.Height <= 0) return;
            using (LinearGradientBrush b = Theme.CreateWindowBrush(r)) e.Graphics.FillRectangle(b, r);
        }

        // ---------------------------------------------------------------- UI

        private void BuildUi()
        {
            SuspendLayout();
            Text = "WOT战绩查询器";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.WindowBg;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            Font = Theme.Cached(9.5f);
            try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { }
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int w = Math.Min(Theme.S(1400), wa.Width - Theme.S(60));
            int h = Math.Min(Theme.S(820), wa.Height - Theme.S(60));
            ClientSize = new Size(w, h);
            MinimumSize = new Size(Theme.S(1000), Theme.S(620));

            // 左侧栏
            _sidebar = new SidePanel();
            _sidebar.StatLabels = new string[] { "已扫描到对局录像数量", "存在封号记录玩家场次", "封号玩家数量", "封号库昵称数量" };
            _sidebar.StatValues = new string[] { "0", "0", "0", "0" };
            _sidebar.Version = "v8.55";
            _navScan = MakeNav(IconKind.Refresh, "重新扫描");
            _navTeamPower = MakeNav(IconKind.Refresh, "查询本场效率");
            _navTeamPower.Click += delegate { LoadTeamPowerManual(); };
            _navTankEncounter = MakeNav(IconKind.Search, "坦克匹配比例");
            _navTankEncounter.Click += delegate { RunWithNav(_navTankEncounter, delegate { using (TankEncounterForm dlg = new TankEncounterForm(_all)) dlg.ShowDialog(this); }); };
            _navBoxPreview = MakeNav(IconKind.Scan, "NGA盒子效率（测试）");
            _navBoxPreview.Click += delegate { RunWithNav(_navBoxPreview, ShowBoxPreview); };
            _navPickDir = MakeNav(IconKind.Info, "选择回放目录");
            _navPickDir.Click += delegate
            {
                if (_scanning) return;
                if (ChooseReplayDir()) StartScan();
            };
            _navScan.Click += delegate { Program.DiagLog("click scan"); StartScan(); };
            _navImport = MakeNav(IconKind.Import, "导入封号名单");
            _navImport.Click += delegate { Program.DiagLog("click import"); ImportBans(); };
            _navBan = MakeNav(IconKind.Refresh, "检查封禁名单更新");
            _navBan.Click += delegate { Program.DiagLog("click ban update"); CheckBanUpdate(); };
            _navOpenBan = MakeNav(IconKind.Info, "打开官网公示");
            _navOpenBan.Click += delegate { Program.DiagLog("click open ban list"); OpenExternal(BanUpdater.ListUrl); };
            _navBanStats = MakeNav(IconKind.Scan, "封禁名单统计");
            _navBanStats.Click += delegate { Program.DiagLog("click ban stats"); RunWithNav(_navBanStats, ShowBanStats); };
            _navLookup = MakeNav(IconKind.Search, "玩家速查");
            _navLookup.Click += delegate { RunWithNav(_navLookup, ShowPlayerLookup); };
            _navAccount = MakeNav(IconKind.Info, "我的账号");
            _navAccount.Click += delegate { Program.DiagLog("click my account"); RunWithNav(_navAccount, ShowMyAccount); };
            _navInfo = MakeNav(IconKind.Info, "使用说明");
            _navInfo.Click += delegate { Program.DiagLog("click info"); RunWithNav(_navInfo, ShowAbout); };
            _navs = new NavButton[] { _navLookup, _navAccount, _navTankEncounter, _navBoxPreview, _navBanStats, _navPickDir, _navInfo };
            _sidebar.Controls.Add(_navLookup);
            _sidebar.Controls.Add(_navAccount);
            _sidebar.Controls.Add(_navBoxPreview);
            _sidebar.Controls.Add(_navBanStats);
            _sidebar.Controls.Add(_navTankEncounter);
            _sidebar.Controls.Add(_navPickDir);
            _sidebar.Controls.Add(_navInfo);

            // 顶部：搜索 / 只看命中 / 统计
            _search = new SearchBox();
            _search.Placeholder = "搜索昵称 / 账号ID / 地图";
            _search.ValueChanged += delegate { ApplyFilter(); };
            _chipHits = new ChipFilter();
            _chipHits.Label = "只看封号场次";
            _chipHits.Checked = true;
            _chipHits.CheckedChanged += delegate
            {
                if (!_updatingChips && _chipHits.Checked)
                {
                    _updatingChips = true;
                    _chipAll.Checked = false;
                    _updatingChips = false;
                }
                ApplyFilter();
                SaveConfig();
            };
            _chipAll = new ChipFilter();
            _chipAll.Label = "全部";
            _chipAll.CheckedChanged += delegate
            {
                if (!_updatingChips && _chipAll.Checked)
                {
                    _updatingChips = true;
                    _chipHits.Checked = false;
                    _updatingChips = false;
                }
                ApplyFilter();
                SaveConfig();
            };
            _chipToday = new ChipFilter();
            _chipToday.Label = "今日";
            _chipToday.CheckedChanged += delegate
            {
                Program.RunLog("chip today=" + _chipToday.Checked);
                if (!_updatingChips && _chipToday.Checked)
                {
                    _updatingChips = true;
                    _chipWeek.Checked = false;
                    _updatingChips = false;
                }
                ApplyFilter();
            };
            _chipWeek = new ChipFilter();
            _chipWeek.Label = "7天";
            _chipWeek.CheckedChanged += delegate
            {
                Program.RunLog("chip week=" + _chipWeek.Checked);
                if (!_updatingChips && _chipWeek.Checked)
                {
                    _updatingChips = true;
                    _chipToday.Checked = false;
                    _updatingChips = false;
                }
                ApplyFilter();
            };
            _stats = new StatsTop();
            _stats.Line1 = "尚未扫描";
            _stats.Line2 = "完全离线运行";

            // 战斗列表
            _battleCard = new CardPanel();
            _battleHeader = new SectionHeader();
            _battleHeader.Title = "战斗记录";
            _battleHeader.ShowDot = true;
            _battleHeader.DotColor = Theme.Accent;
            _battleList = new BattleList();
            _battleList.SelectionChanged += delegate { ShowBattle(_battleList.SelectedRow as BattleRecord); };
            _battleCard.Controls.Add(_battleHeader);
            _battleCard.Controls.Add(_battleList);

            // 我方 / 敌方
            _teamCardA = new CardPanel();
            _teamHeaderA = new SectionHeader();
            _teamHeaderA.ShowDot = true;
            _teamHeaderA.DotColor = Theme.Friendly;
            _teamHeaderA.Title = "我方";
            _teamListA = new TeamList();
            _teamListA.RowDoubleClicked += delegate(object row) { ShowPlayerInfo(row as PlayerEntry); };
            _teamCardA.Controls.Add(_teamHeaderA);
            _teamCardA.Controls.Add(_teamListA);

            _teamCardB = new CardPanel();
            _teamHeaderB = new SectionHeader();
            _teamHeaderB.ShowDot = true;
            _teamHeaderB.DotColor = Theme.Enemy;
            _teamHeaderB.Title = "敌方";
            _teamListB = new TeamList();
            _teamListB.RowDoubleClicked += delegate(object row) { ShowPlayerInfo(row as PlayerEntry); };
            _teamCardB.Controls.Add(_teamHeaderB);
            _teamCardB.Controls.Add(_teamListB);

            _teamListA.PowerHover += delegate(PlayerEntry p, Point screen) { ShowPlayerTip(p, screen); };
            _teamListA.PowerLeave += delegate { HidePlayerTip(); };
            _teamListB.PowerHover += delegate(PlayerEntry p, Point screen) { ShowPlayerTip(p, screen); };
            _teamListB.PowerLeave += delegate { HidePlayerTip(); };

            // 底部信息条
            _bottomCard = new CardPanel();
            _cover = new CoverBox();
            _cover.Caption = "战";
            _bottomInfo = new InfoText();
            _btnCopy = new FlatButton();
            _btnCopy.Text = "复制封号名单";
            _btnCopy.ShowBorder = true;
            _btnCopy.Click += delegate { CopyBannedOfBattle(); };
            _btnRefreshReplays = new FlatButton();
            _btnRefreshReplays.Text = "刷新回放";
            _btnRefreshReplays.ShowBorder = true;
            _btnRefreshReplays.Click += delegate { CheckForNewReplays(true); };

            _btnExportCsv = new FlatButton();
            _btnExportCsv.Text = "导出 CSV";
            _btnExportCsv.ShowBorder = true;
            _btnExportCsv.Click += delegate { ExportHits(); };
            _bottomCard.Controls.Add(_cover);
            _bottomCard.Controls.Add(_bottomInfo);
            _bottomCard.Controls.Add(_btnRefreshReplays);

            Controls.Add(_sidebar);
            _replayWatchTimer = new System.Windows.Forms.Timer();
            _replayWatchTimer.Interval = 60000;
            _replayWatchTimer.Tick += delegate { CheckForNewReplays(false); };
            _replayWatchTimer.Start();
            Activated += delegate { CheckForNewReplays(false); };
            Shown += delegate
            {
                try
                {
                    string __about = Environment.GetEnvironmentVariable("WOTBM_OPEN_ABOUT");
                    string __acct = Environment.GetEnvironmentVariable("WOTBM_OPEN_ACCOUNT");
                    string __batch = Environment.GetEnvironmentVariable("WOTBM_OPEN_BATCH");
                    string __diag = Environment.GetEnvironmentVariable("WOTBM_EXPORT_DIAG");
                    string __banstats = Environment.GetEnvironmentVariable("WOTBM_OPEN_BANSTATS");
                    string __box = Environment.GetEnvironmentVariable("WOTBM_BOX_PREVIEW");
                    string __lookup = Environment.GetEnvironmentVariable("WOTBM_OPEN_LOOKUP");
                    string __hist = Environment.GetEnvironmentVariable("WOTBM_OPEN_HISTORY");
                    string __tank = Environment.GetEnvironmentVariable("WOTBM_OPEN_TANK");
                    if (__about == "1" || __acct == "1" || __batch == "1" || __diag == "1" || __banstats == "1" || __box == "1" || __lookup == "1" || __hist == "1" || __tank == "1")
                    {
                        System.Windows.Forms.Timer __t = new System.Windows.Forms.Timer();
                        __t.Interval = 9000;
                        __t.Tick += delegate
                        {
                            __t.Stop(); __t.Dispose();
                            try
                            {
                                if (__about == "1") ShowAbout();
                                else if (__acct == "1") ShowMyAccount();
                                else if (__box == "1") { Program.RunLog("box env hook"); ShowBoxPreview(); }
                                else if (__banstats == "1") ShowBanStats();
                                else if (__lookup == "1") ShowPlayerLookup();
                                else if (__hist == "1") { string hn = Environment.GetEnvironmentVariable("WOTBM_HISTORY_NICK"); using (BattleHistoryForm dlg = new BattleHistoryForm(string.IsNullOrEmpty(hn) ? "Lance.Garfield" : hn)) dlg.ShowDialog(this); }
                                else if (__tank == "1") { RunWithNav(_navTankEncounter, delegate { using (TankEncounterForm dlg = new TankEncounterForm(_all)) dlg.ShowDialog(this); }); }
                                else if (__diag == "1") { string dp = Program.ExportDiagnostics(); Program.RunLog("diag exported " + dp); }
                                else
                                {
                                    BanInfo fb = new BanInfo();
                                    fb.Nickname = "测试玩家";
                                    string bd = Environment.GetEnvironmentVariable("WOTBM_OPEN_BATCH_DAY");
                                    fb.Day = string.IsNullOrEmpty(bd) ? "2026-11-06" : bd;
                                    fb.Reason = "违规使用脚本";
                                    fb.Duration = "永久";
                                    ShowBanBatch(fb);
                                }
                            }
                            catch { }
                        };
                        __t.Start();
                    }
                }
                catch { }
            };
            Controls.Add(_search);
            Controls.Add(_chipHits);
            Controls.Add(_chipAll);
            Controls.Add(_chipToday);
            Controls.Add(_chipWeek);
            Controls.Add(_stats);
            Controls.Add(_battleCard);
            Controls.Add(_teamCardA);
            Controls.Add(_teamCardB);
            Controls.Add(_bottomCard);

            Resize += delegate { LayoutUi(); };
            LayoutUi();
            ResumeLayout(false);
        }

        private void SetNav(NavButton active)
        {
            if (_navs == null) return;
            foreach (NavButton b in _navs)
            {
                if (b == null) continue;
                bool on = (b == active);
                if (b.Active != on) { b.Active = on; b.Invalidate(); }
            }
        }

        private void RunWithNav(NavButton nav, Action action)
        {
            SetNav(nav);
            try { if (action != null) action(); }
            finally { SetNav(null); }
        }
        private NavButton MakeNav(IconKind icon, string label)
        {
            NavButton b = new NavButton();
            b.Icon = icon;
            b.Label = label;
            return b;
        }

        private void LayoutUi()
        {
            int W = ClientSize.Width;
            int H = ClientSize.Height;
            if (W < Theme.S(760) || H < Theme.S(480)) return;
            int side = Theme.S(190);
            int pad = Theme.S(18);

            _sidebar.Bounds = new Rectangle(0, 0, side, H);
            int navX = Theme.S(12);
            int navW = side - Theme.S(24);
            int y = Theme.S(92);
            if (_navs == null) _navs = new NavButton[] { _navLookup, _navAccount, _navTankEncounter, _navBoxPreview, _navBanStats, _navPickDir, _navInfo };
            foreach (NavButton b in _navs)
            {
                b.Bounds = new Rectangle(navX, y, navW, Theme.S(40));
                y += Theme.S(44);
            }
            _sidebar.NavEndY = y;

            int x = side + pad;
            int right = W - pad;
            int topH = Theme.S(52);
            _search.Bounds = new Rectangle(x, Theme.S(10), Theme.S(300), Theme.S(34));
            _chipHits.Bounds = new Rectangle(x + Theme.S(312), Theme.S(12), Theme.S(108), Theme.S(30));
            _chipAll.Bounds = new Rectangle(x + Theme.S(312) + Theme.S(116), Theme.S(12), Theme.S(78), Theme.S(30));
            _chipToday.Bounds = new Rectangle(x + Theme.S(514), Theme.S(12), Theme.S(56), Theme.S(30));
            _chipWeek.Bounds = new Rectangle(x + Theme.S(578), Theme.S(12), Theme.S(56), Theme.S(30));
            _stats.Bounds = new Rectangle(right - Theme.S(430), Theme.S(6), Theme.S(430), Theme.S(40));

            int contentTop = topH + Theme.S(12);
            int bottomH = Theme.S(82);
            int bottomY = H - pad - bottomH;
            int contentH = Math.Max(Theme.S(150), bottomY - Theme.S(12) - contentTop);
            int battleW = Theme.S(430);
            _battleCard.Bounds = new Rectangle(x, contentTop, battleW, contentH);

            int teamsX = x + battleW + Theme.S(12);
            int teamsW = right - teamsX;
            int teamH = (contentH - Theme.S(12)) / 2;
            _teamCardA.Bounds = new Rectangle(teamsX, contentTop, teamsW, teamH);
            _teamCardB.Bounds = new Rectangle(teamsX, contentTop + teamH + Theme.S(12), teamsW, contentH - teamH - Theme.S(12));

            _bottomCard.Bounds = new Rectangle(x, bottomY, right - x, bottomH);

            LayoutCard(_battleCard, _battleHeader, _battleList, Theme.S(14), Theme.S(10), Theme.S(14), Theme.S(12), Theme.S(30));
            LayoutCard(_teamCardA, _teamHeaderA, _teamListA, Theme.S(14), Theme.S(10), Theme.S(14), Theme.S(12), Theme.S(30));
            LayoutCard(_teamCardB, _teamHeaderB, _teamListB, Theme.S(14), Theme.S(10), Theme.S(14), Theme.S(12), Theme.S(30));

            int bottomH2 = _bottomCard.Height;
            int coverW = Theme.S(168);
            int coverH = Theme.S(56);
            _cover.Bounds = new Rectangle(Theme.S(16), (bottomH2 - coverH) / 2, coverW, coverH);
            int buttonsW = Theme.S(120);
            int infoX = Theme.S(16) + coverW + Theme.S(16);
            int infoW = _bottomCard.Width - infoX - buttonsW - Theme.S(14);
            _bottomInfo.Bounds = new Rectangle(infoX, Theme.S(10), Math.Max(Theme.S(120), infoW), bottomH - Theme.S(20));
            int bh = Theme.S(32);
            int by = (bottomH - bh) / 2;
            int rightX = _bottomCard.Width - Theme.S(16);
            _btnRefreshReplays.Bounds = new Rectangle(rightX - Theme.S(104), by, Theme.S(104), bh);

            if (Program.Diag)
            {
                Program.DiagLog(string.Format("layout client={0}x{1} side={2} battle=({3},{4},{5}x{6}) teamA=({7},{8},{9}x{10}) teamB=({11},{12},{13}x{14}) bottom=({15},{16},{17}x{18})",
                    W, H, side,
                    _battleCard.Left, _battleCard.Top, _battleCard.Width, _battleCard.Height,
                    _teamCardA.Left, _teamCardA.Top, _teamCardA.Width, _teamCardA.Height,
                    _teamCardB.Left, _teamCardB.Top, _teamCardB.Width, _teamCardB.Height,
                    _bottomCard.Left, _bottomCard.Top, _bottomCard.Width, _bottomCard.Height));
            }
        }

        private static void LayoutCard(CardPanel card, SectionHeader header, Control list,
            int padL, int padT, int padR, int padB, int headerH)
        {
            int w = Math.Max(0, card.Width - padL - padR);
            int h = Math.Max(0, card.Height - padT - padB);
            header.Bounds = new Rectangle(padL, padT, w, headerH);
            list.Bounds = new Rectangle(padL, padT + headerH, w, Math.Max(0, h - headerH));
        }

        // ---------------------------------------------------------------- config

        private void LoadConfig()
        {
            try
            {
                if (File.Exists(_configPath))
                {
                    foreach (string line in File.ReadAllLines(_configPath, Encoding.UTF8))
                    {
                        int i = line.IndexOf('=');
                        if (i <= 0) continue;
                        string k = line.Substring(0, i).Trim();
                        string v = line.Substring(i + 1).Trim();
                        if (k == "replays_dir") _replayDir = v;
                        else if (k == "only_hits")
                        {
                            _updatingChips = true;
                            _chipHits.Checked = (v == "1");
                            _chipAll.Checked = (v != "1");
                            _updatingChips = false;
                        }
                    }
                }
            }
            catch { }
            if (string.IsNullOrEmpty(_replayDir) || !Directory.Exists(_replayDir))
            {
                _replayDir = DetectReplayDir();
            }
        }

        private void SaveConfig()
        {
            try
            {
                string text = "replays_dir=" + _replayDir + "\r\n"
                    + "only_hits=" + (_chipHits.Checked ? "1" : "0") + "\r\n";
                File.WriteAllText(_configPath, text, new UTF8Encoding(false));
            }
            catch { }
        }

        private static string DetectReplayDir()
        {
            string legacy = TryLegacyConfigDir();
            if (legacy != null) return legacy;
            string[] candidates = new string[]
            {
                @"D:\World_of_Tanks_CN\replays",
                @"C:\World_of_Tanks_CN\replays",
                @"D:\World_of_Tanks\replays",
                @"C:\World_of_Tanks\replays",
                @"D:\Games\World_of_Tanks_CN\replays",
                @"C:\Games\World_of_Tanks_CN\replays",
                @"D:\Games\World_of_Tanks\replays",
                @"C:\Games\World_of_Tanks\replays"
            };
            foreach (string c in candidates) if (Directory.Exists(c)) return c;
            string[] envCandidates = new string[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Wargaming.net\WorldOfTanks\replays"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Wargaming.net\WorldOfTanks\replays"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"World_of_Tanks_CN\replays"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"World of Tanks\replays")
            };
            foreach (string c in envCandidates) if (Directory.Exists(c)) return c;
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    if (!d.IsReady) continue;
                    string root = d.RootDirectory.FullName;
                    string[] subs = new string[]
                    {
                        @"World_of_Tanks_CN\replays", @"World_of_Tanks\replays",
                        @"Games\World_of_Tanks_CN\replays", @"Games\World_of_Tanks\replays",
                        @"Games\WOT\replays", @"WOT\replays", @"坦克世界\replays"
                    };
                    foreach (string s in subs)
                    {
                        string p = Path.Combine(root, s);
                        if (Directory.Exists(p)) return p;
                    }
                }
            }
            catch { }
            return "";
        }

        private static string TryLegacyConfigDir()
        {
            try
            {
                string p = @"D:\World_of_Tanks_CN\挂狗监视器\config.json";
                if (!File.Exists(p)) return null;
                string text = File.ReadAllText(p, Encoding.UTF8);
                Match m = Regex.Match(text, "\"replays_dir\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
                if (!m.Success) return null;
                string dir = m.Groups[1].Value.Replace("\\\\", "\\").Replace("\\/", "/");
                if (Directory.Exists(dir)) return dir;
            }
            catch { }
            return null;
        }

        private bool ChooseReplayDir()
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "请选择《坦克世界》的回放目录（通常在游戏目录下的 replays 文件夹）";
                dlg.ShowNewFolderButton = false;
                if (Directory.Exists(_replayDir)) dlg.SelectedPath = _replayDir;
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _replayDir = dlg.SelectedPath;
                    SaveConfig();
                    return true;
                }
            }
            return false;
        }

        // ---------------------------------------------------------------- scan

        private void OnShown()
        {
            if (string.IsNullOrEmpty(_replayDir) || !Directory.Exists(_replayDir))
            {
                if (!ChooseReplayDir())
                {
                    _stats.Line1 = "未找到回放目录";
                    _stats.Line2 = "请点击左侧“重新扫描”重新选择目录";
                    _stats.Invalidate();
                    return;
                }
            }
            StartScan();
        }

        private void StartScan()
        {
            if (_scanning) return;
            if (string.IsNullOrEmpty(_replayDir) || !Directory.Exists(_replayDir))
            {
                if (!ChooseReplayDir()) return;
            }
            if (!Directory.Exists(_replayDir)) return;
            SaveConfig();
            Program.RunLog("scan start dir=" + _replayDir);
            SetScanning(true);
            _worker = new BackgroundWorker();
            _worker.WorkerReportsProgress = true;
            _worker.DoWork += delegate(object sender, DoWorkEventArgs e)
            {
                e.Result = ScanDirectory((BackgroundWorker)sender, (string)e.Argument);
            };
            _worker.ProgressChanged += delegate(object sender, ProgressChangedEventArgs e)
            {
                ScanProgress p = e.UserState as ScanProgress;
                if (p == null) return;
                _bottomInfo.Title = string.Format("正在扫描回放… {0}/{1}", p.Done, p.Total);
                _bottomInfo.Sub = _replayDir;
                _bottomInfo.Progress = p.Total <= 0 ? 0f : (float)p.Done / p.Total;
                _bottomInfo.Invalidate();
                _stats.Line1 = "正在扫描回放目录…";
                _stats.Invalidate();
            };
            _worker.RunWorkerCompleted += delegate(object sender, RunWorkerCompletedEventArgs e)
            {
                SetScanning(false);
                OnScanCompleted(e);
            };
            _worker.RunWorkerAsync(_replayDir);
        }

        private sealed class ScanProgress
        {
            public int Done;
            public int Total;
        }

        /// <summary>检查回放目录里的新文件/更新文件，只解析变化的部分（手动或自动定时触发）。</summary>
        private void CheckForNewReplays(bool manual)
        {
            if (_replayRefreshRunning || _scanning) return;
            if (string.IsNullOrEmpty(_replayDir) || !Directory.Exists(_replayDir)) return;
            if (!manual && (DateTime.UtcNow - _lastAutoReplayCheckUtc).TotalSeconds < 15) return;
            _lastAutoReplayCheckUtc = DateTime.UtcNow;
            _replayRefreshRunning = true;
            Program.RunLog("replay refresh check manual=" + manual + " dir=" + _replayDir);
            Thread th = new Thread(delegate()
            {
                List<BattleRecord> added = new List<BattleRecord>();
                List<string> errors = new List<string>();
                Dictionary<string, long> changed = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    DirectoryInfo di = new DirectoryInfo(_replayDir);
                    FileInfo[] infos;
                    try { infos = di.GetFiles("*.wotreplay", SearchOption.AllDirectories); }
                    catch { infos = di.GetFiles("*.wotreplay", SearchOption.TopDirectoryOnly); }
                    Array.Sort(infos, delegate(FileInfo a, FileInfo b) { return b.LastWriteTime.CompareTo(a.LastWriteTime); });
                    foreach (FileInfo fi in infos)
                    {
                        long known;
                        if (_knownReplayFiles.TryGetValue(fi.FullName, out known) && known == fi.LastWriteTimeUtc.Ticks) continue;
                        try
                        {
                            BattleRecord rec = ReplayParser.Parse(fi.FullName);
                            if (rec != null)
                            {
                                added.Add(rec);
                                changed[fi.FullName] = fi.LastWriteTimeUtc.Ticks;
                            }
                            else errors.Add(fi.FullName + "：未解析出数据");
                        }
                        catch (Exception ex) { errors.Add(fi.FullName + "：" + ex.Message); }
                    }
                }
                catch (Exception ex) { errors.Add("刷新回放失败：" + ex.Message); }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _replayRefreshRunning = false;
                        if (IsDisposed) return;
                        if (added.Count == 0)
                        {
                            if (manual) SetSidebarStatus("没有发现新的回放文件", false);
                            Program.RunLog("replay refresh none manual=" + manual + " errors=" + errors.Count);
                            return;
                        }
                        foreach (KeyValuePair<string, long> kv in changed) _knownReplayFiles[kv.Key] = kv.Value;
                        foreach (BattleRecord rec in added)
                        {
                            _all.RemoveAll(delegate(BattleRecord x) { return string.Equals(x.Path, rec.Path, StringComparison.OrdinalIgnoreCase); });
                            _all.Add(rec);
                        }
            BackfillPlayerData();
                        BuildPlayerIndex();
                        ApplyLatestPlayerInfo();
                        LocalBattleStore.Records = _all;
                        ReplayCache.Save(_all);
            BackfillPlayerData();
                        ApplyBans();
                        ApplyFilter();
                        UpdateStats();
                        StartOfficialAccountBackfill();
                        SetSidebarStatus("已刷新回放：新增/更新 " + added.Count + " 场", false);
                        Program.RunLog("replay refresh done added=" + added.Count + " total=" + _all.Count + " errors=" + errors.Count);
                    });
                }
                catch { _replayRefreshRunning = false; }
            });
            th.IsBackground = true;
            th.Start();
        }
        private ScanResult ScanDirectory(BackgroundWorker worker, string dir)
        {
            ScanResult result = new ScanResult();
            DirectoryInfo di = new DirectoryInfo(dir);
            FileInfo[] infos;
            try { infos = di.GetFiles("*.wotreplay", SearchOption.AllDirectories); }
            catch { infos = di.GetFiles("*.wotreplay", SearchOption.TopDirectoryOnly); }
            Array.Sort(infos, delegate(FileInfo a, FileInfo b)
            {
                return b.LastWriteTime.CompareTo(a.LastWriteTime);
            });
            int total = infos.Length;
            Dictionary<string, ReplayCache.Entry> cache = ReplayCache.Load();
            for (int i = 0; i < total; i++)
            {
                string path = infos[i].FullName;
                try
                {
                    ReplayCache.Entry cached;
                    if (cache.TryGetValue(path, out cached) && cached.Length == infos[i].Length && cached.Ticks == infos[i].LastWriteTimeUtc.Ticks)
                    {
                        result.Records.Add(cached.Record);
                    }
                    else
                    {
                        BattleRecord rec = ReplayParser.Parse(path);
                        if (rec != null) result.Records.Add(rec);
                        else result.Errors.Add(path + "：未解析出数据");
                    }
                }
                catch (Exception ex)
                {
                    if (result.Errors.Count < 2000) result.Errors.Add(path + "：" + ex.Message);
                }
                if (i % 4 == 0 || i == total - 1)
                {
                    ScanProgress p = new ScanProgress();
                    p.Done = i + 1;
                    p.Total = total;
                    worker.ReportProgress(0, p);
                }
            }
            return result;
        }

        private void SetScanning(bool busy)
        {
            _scanning = busy;
            _navScan.Enabled = !busy;
            _navPickDir.Enabled = !busy;
            _navBoxPreview.Enabled = !busy;
            _navTeamPower.Enabled = !busy;
            _navImport.Enabled = !busy;
            _navBan.Enabled = !busy;
            _navOpenBan.Enabled = !busy;
            _navBanStats.Enabled = !busy;
            _navAccount.Enabled = !busy;
            _search.Enabled = !busy;
            _chipHits.Enabled = !busy;
            _chipAll.Enabled = !busy;
            _btnCopy.Enabled = !busy;
            if (_btnRefreshReplays != null) _btnRefreshReplays.Enabled = !busy;
            _bottomInfo.Progress = busy ? 0f : -1f;
            if (!busy) _bottomInfo.Invalidate();
        }

        private void OnScanCompleted(RunWorkerCompletedEventArgs e)
        {
            if (e.Error != null)
            {
                DarkMessageBox.Show(this, "扫描失败：" + e.Error.Message, "错误");
                return;
            }
            ScanResult r = (ScanResult)e.Result;
            _all.Clear();
            _all.AddRange(r.Records);
            ReplayCache.Save(r.Records);
            LocalBattleStore.Records = _all;
            _knownReplayFiles.Clear();
            foreach (BattleRecord rb in r.Records)
            {
                try { _knownReplayFiles[rb.Path] = File.GetLastWriteTimeUtc(rb.Path).Ticks; } catch { }
            }
                        BackfillPlayerData();
            BuildPlayerIndex();
            ApplyLatestPlayerInfo();
                        BackfillPlayerData();
            WriteErrorLog(r.Errors);
            ApplyBans();
            ApplyFilter();
            UpdateStats();
            StartOfficialAccountBackfill();
            try { string envSearch = Environment.GetEnvironmentVariable("WOTBM_SEARCH"); if (!string.IsNullOrEmpty(envSearch)) { _search.Text = envSearch; ApplyFilter(); } } catch { }
            Program.DiagLog(string.Format("scan done records={0} errors={1} unique={2}",
                _all.Count, r.Errors.Count, _uniqueBanned));
            if (r.Errors.Count > 0)
            {
                _stats.Line2 = string.Format("封号库 {0:N0} 条 · 解析失败 {1} 场",
                    _bans.Count, r.Errors.Count);
                _stats.Invalidate();
            }
            Program.RunLog(string.Format("scan done dir={0} records={1} errors={2}", _replayDir, _all.Count, r.Errors.Count));
            if (_all.Count == 0)
            {
                _stats.Line1 = "未找到回放文件";
                _stats.Line2 = "当前目录：" + _replayDir;
                _stats.Invalidate();
                string msg;
                if (r.Errors.Count > 0)
                    msg = "在回放目录：\n" + _replayDir + "\n找到 " + r.Errors.Count + " 个文件但都无法解析（详见 parse_errors.log）。\n\n是否重新选择回放目录？";
                else
                    msg = "在回放目录：\n" + _replayDir + "\n没有找到 .wotreplay 回放文件。\n\n如果游戏里已开启保存录像，说明目录不对，是否重新选择回放目录？";
                if (DarkMessageBox.Ask(this, msg, "未找到回放"))
                {
                    if (ChooseReplayDir()) StartScan();
                }
            }
        }

        private void WriteErrorLog(List<string> errors)
        {
            try
            {
                string p = Path.Combine(_exeDir, "parse_errors.log");
                if (errors == null || errors.Count == 0)
                {
                    if (File.Exists(p)) File.Delete(p);
                    return;
                }
                File.WriteAllLines(p, errors.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        // ---------------------------------------------------------------- data

        private void ApplyBans()
        {
            HashSet<string> uniq = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (BattleRecord b in _all)
            {
                int cnt = 0;
                foreach (PlayerEntry p in b.Players)
                {
                    p.Ban = null;
                    p.MatchedByAccount = false;
                    BanInfo info;
                    bool byAcc;
                    if (_bans.TryMatch(p.Name, p.AccountId, out info, out byAcc))
                    {
                        p.Ban = info;
                        p.MatchedByAccount = byAcc;
                        cnt++;
                        uniq.Add(p.Name);
                    }
                }
                b.BannedCount = cnt;
            }
            _uniqueBanned = uniq.Count;

            // 用所有回放里的账号ID建立昵称 -> 账号ID 兜底映射（未打完的回放没有账号ID时可用）
            _accountByNick.Clear();
            foreach (BattleRecord b in _all)
            {
                foreach (PlayerEntry p in b.Players)
                {
                    if (!string.IsNullOrEmpty(p.AccountId) && !string.IsNullOrEmpty(p.Name))
                        _accountByNick[p.Name] = p.AccountId;
                }
            }
        }

        private void ApplyFilter()
        {
            if (_scanning) return;
            string q = (_search.Text ?? "").Trim();
            bool onlyHits = _chipHits.Checked;
            bool todayOnly = _chipToday != null && _chipToday.Checked;
            bool weekOnly = _chipWeek != null && _chipWeek.Checked;
            DateTime rangeToday = DateTime.Today;
            PlayerEntry searchPlayer = FindPlayerByQuery(q);
            bool searchById = IsAllDigits(q) && q.Length >= 5;
            List<BattleRecord> view = new List<BattleRecord>();
            foreach (BattleRecord b in _all)
            {
                if (onlyHits && b.BannedCount == 0) continue;
                if (todayOnly && b.Time.Date != rangeToday) continue;
                if (weekOnly && b.Time.Date < rangeToday.AddDays(-6)) continue;
                if (q.Length > 0)
                {
                    if (searchPlayer != null)
                    {
                        if (!BattleHasPlayer(b, q, searchById)) continue;
                    }
                    else if (!Matches(b, q)) continue;
                }
                view.Add(b);
            }
            view.Sort(delegate(BattleRecord a, BattleRecord c)
            {
                int cmp = c.Time.CompareTo(a.Time);
                if (cmp != 0) return cmp;
                return string.CompareOrdinal(a.Path, c.Path);
            });
            _view = view;
            _battleHeader.RightText = string.Format("{0} 场", view.Count);
            _battleHeader.Invalidate();
            if ((todayOnly || weekOnly) && _bottomInfo != null) _bottomInfo.Sub = "日期筛选：" + (todayOnly ? "今日" : "近 7 天") + " · " + view.Count + " 场";
            _battleList.SetRows(view);
            if (searchPlayer != null)
            {
                _battleHeader.RightText = string.Format("{0} 场 · 玩家匹配", view.Count);
                _battleHeader.Invalidate();
                BanInfo info = null;
                bool byAcc = false;
                _bans.TryMatch(searchPlayer.Name, searchPlayer.AccountId, out info, out byAcc);
                string idText = string.IsNullOrEmpty(searchPlayer.AccountId) ? "" : ("（" + searchPlayer.AccountId + "）");
                string banText = info == null
                    ? "未在封禁名单"
                    : ("封禁：" + (string.IsNullOrEmpty(info.Day) ? "—" : info.Day) + " " + (string.IsNullOrEmpty(info.Reason) ? "" : info.Reason));
                SetSidebarStatus("搜索玩家：" + searchPlayer.Name + idText + " · 匹配 " + view.Count + " 场 · " + banText, info != null);
                if (view.Count > 0)
                {
                    _battleList.SelectedIndex = 0;
                    ShowBattle(view[0]);
                }
            }
            else if (q.Length > 0)
            {
                SetSidebarStatus("搜索：" + q + " · " + view.Count + " 场", false);
            }
            UpdateStats();
            Program.DiagLog(string.Format("filter view={0} onlyHits={1} q='{2}' player={3}", view.Count, onlyHits, q, searchPlayer == null ? "-" : searchPlayer.Name));
        }

        private static bool IsAllDigits(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++) if (s[i] < '0' || s[i] > '9') return false;
            return true;
        }

        private PlayerEntry FindPlayerByQuery(string q)
        {
            if (string.IsNullOrEmpty(q) || q.Length < 2) return null;
            bool numeric = IsAllDigits(q) && q.Length >= 5;
            foreach (BattleRecord b in _all)
            {
                if (b == null || b.Players == null) continue;
                foreach (PlayerEntry p in b.Players)
                {
                    if (p == null) continue;
                    if (numeric && string.Equals(p.AccountId, q, StringComparison.Ordinal)) return p;
                    if (!numeric && string.Equals(p.Name, q, StringComparison.OrdinalIgnoreCase)) return p;
                }
            }
            return null;
        }

        private static bool BattleHasPlayer(BattleRecord b, string q, bool byAccountId)
        {
            if (b == null || b.Players == null) return false;
            foreach (PlayerEntry p in b.Players)
            {
                if (p == null) continue;
                if (byAccountId && string.Equals(p.AccountId, q, StringComparison.Ordinal)) return true;
                if (!byAccountId && string.Equals(p.Name, q, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static bool Matches(BattleRecord b, string q)
        {
            if ((b.MapDisplay ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if ((b.RecorderName ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            foreach (PlayerEntry p in b.Players)
            {
                if ((p.Name ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        private void UpdateStats()
        {
            int hitBattles = 0;
            foreach (BattleRecord b in _all) if (b.BannedCount > 0) hitBattles++;
            _stats.Line1 = string.Format("已扫描录像 {0} 场 · 含封号玩家 {1} 场 · 涉及 {2} 名", _all.Count, hitBattles, _uniqueBanned);
            _stats.Line2 = string.Format("封号库 {0:N0} 条 · 最新封禁 {1}",
                _bans.Count, string.IsNullOrEmpty(_bans.LatestDay) ? "—" : _bans.LatestDay);
            _sidebar.StatValues = new string[]
            {
                _all.Count.ToString(),
                hitBattles.ToString(),
                _uniqueBanned.ToString(),
                _bans.Count.ToString("N0")
            };
            _stats.Invalidate();
            _sidebar.Invalidate();
        }

        private void UpdateBottomInfo(BattleRecord b)
        {
            _bottomInfo.Progress = -1f;
            if (b == null)
            {
                _cover.Caption = "战";
                _cover.Thumb = null;
                _bottomInfo.Title = "请在左侧选择一场战斗";
                _bottomInfo.Sub = "双击右侧玩家可查看玩家信息、官网资料与偶游战力。";
                _cover.Invalidate();
                _bottomInfo.Invalidate();
                return;
            }
            string first = "战";
            if (!string.IsNullOrEmpty(b.MapDisplay)) first = b.MapDisplay.Substring(0, 1);
            _cover.Caption = first;
            _cover.Thumb = MapThumbs.Get(b.MapName);
            _bottomInfo.Title = string.Format("{0} · {1}", b.MapDisplay, b.Mode);
            _bottomInfo.Sub = string.Format("{0} · {1} · 用时 {2} · 录制者 {3} · 本场存在封号记录 {4} 人",
                b.FullTimeText, b.Result, b.DurationText, b.RecorderName, b.BannedCount);
            _cover.Invalidate();
            _bottomInfo.Invalidate();
        }

        private void ShowBattle(BattleRecord b)
        {
            HidePlayerTip();
            if (b == null)
            {
                _teamListA.SetRows(new List<object>());
                _teamListB.SetRows(new List<object>());
                _friendly = new List<PlayerEntry>();
                _enemy = new List<PlayerEntry>();
                _teamABan = 0;
                _teamBBan = 0;
                _teamHeaderA.RightText = "";
                _teamHeaderB.RightText = "";
                _teamHeaderA.Invalidate();
                _teamHeaderB.Invalidate();
                UpdateBottomInfo(null);
                return;
            }

            List<PlayerEntry> friendly = new List<PlayerEntry>();
            List<PlayerEntry> enemy = new List<PlayerEntry>();
            foreach (PlayerEntry p in b.Players)
            {
                p.IsSelf = string.Equals(p.Name, b.RecorderName, StringComparison.OrdinalIgnoreCase);
                int myTeam = b.RecorderTeam > 0 ? b.RecorderTeam : 1;
                if (p.Team == myTeam) friendly.Add(p);
                else if (p.Team > 0) enemy.Add(p);
                else friendly.Add(p);
            }
            Comparison<PlayerEntry> cmp = delegate(PlayerEntry a, PlayerEntry c)
            {
                // 封号玩家置顶
                int ba = a.Banned ? 0 : 1;
                int bd = c.Banned ? 0 : 1;
                if (ba != bd) return ba - bd;
                // 其余按本局战斗力从大到小；无对局数据的排在最后
                int pa = a.Stats != null ? a.Stats.Power : -1;
                int pc = c.Stats != null ? c.Stats.Power : -1;
                if (pa != pc) return pc - pa;
                return string.Compare(a.Name, c.Name, StringComparison.OrdinalIgnoreCase);
            };
            friendly.Sort(cmp);
            enemy.Sort(cmp);

            int fa = 0, fb = 0;
            foreach (PlayerEntry p in friendly) if (p.Banned) fa++;
            foreach (PlayerEntry p in enemy) if (p.Banned) fb++;

            _teamListA.SetRows(friendly);
            _teamListB.SetRows(enemy);
            _teamHeaderA.Title = "队友";
            _teamHeaderB.Title = "对手";
            _friendly = friendly;
            _enemy = enemy;
            _teamABan = fa;
            _teamBBan = fb;
            _teamHeaderA.RightText = string.Format("{0} 人 · 封号 {1}", friendly.Count, fa);
            _teamHeaderB.RightText = string.Format("{0} 人 · 封号 {1}", enemy.Count, fb);
            _teamHeaderA.Invalidate();
            _teamHeaderB.Invalidate();
            UpdateBottomInfo(b);

            Program.DiagLog(string.Format("battle map={0} result={1} recTeam={2} friendly={3} enemy={4}",
                b.MapDisplay, b.Result, b.RecorderTeam, friendly.Count, enemy.Count));
        }

        // ---------------------------------------------------------------- actions

        private BattleRecord CurrentBattle()
        {
            return _battleList.SelectedRow as BattleRecord;
        }

        private static int OujValue(string nick)
        {
            string s = OujPowerService.Display(nick);
            int v;
            if (s != null && s != "—" && s != "…" && int.TryParse(s, out v)) return v;
            return -1;
        }

        /// <summary>启动后优先查询“我的账号”官方/偶游数据，之后再延迟加载其他人的效率。</summary>
        private void StartStartupAccountPrefetch()
        {
            if (!_startupPriority) return;
            string accountId = "";
            string nick = "";
            try
            {
                foreach (BattleRecord b in _all)
                {
                    if (b == null || b.Players == null) continue;
                    foreach (PlayerEntry p in b.Players)
                    {
                        if (p == null) continue;
                        if (p.IsSelf || (!string.IsNullOrEmpty(b.RecorderName) && string.Equals(p.Name, b.RecorderName, StringComparison.OrdinalIgnoreCase)))
                        {
                            accountId = p.AccountId;
                            nick = p.Name;
                            break;
                        }
                    }
                    if (!string.IsNullOrEmpty(nick)) break;
                }
            }
            catch { }
            Program.RunLog("startup prefetch account=" + accountId + " nick=" + nick);
            Thread th = new Thread(delegate()
            {
                try
                {
                    if (!string.IsNullOrEmpty(accountId))
                    {
                        string msg;
                        OfficialPrefetch.TryFetchAndCache(accountId, out msg);
                    }
                }
                catch { }
                try
                {
                    if (!string.IsNullOrEmpty(nick) || !string.IsNullOrEmpty(accountId))
                    {
                        string key = string.IsNullOrEmpty(accountId) ? ("pn:" + nick) : ("id:" + accountId);
                        string url = string.IsNullOrEmpty(accountId)
                            ? ("https://wotbox.ouj.com/wotbox/index.php?r=default/index&pn=" + Uri.EscapeDataString(nick))
                            : ("https://wotbox.ouj.com/wotbox/index.php?r=default/index&pid=" + Uri.EscapeDataString(accountId));
                        try
                        {
                            string html = OujPowerService.FetchHtml(url);
                            if (!string.IsNullOrEmpty(html)) OujHtmlCache.Save(key, html);
                        }
                        catch (Exception ex) { Program.RunLog("startup ouj prefetch fail: " + ex.Message); }
                    }
                }
                catch { }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        Program.RunLog("startup prefetch done, delay other players 60s");
                        ScheduleTeamPowerLoad(60000);
                    });
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }

        private void ScheduleTeamPowerLoad(int delayMs)
        {
            try
            {
                if (_teamDelayTimer != null)
                {
                    _teamDelayTimer.Stop();
                    _teamDelayTimer.Dispose();
                    _teamDelayTimer = null;
                }
                _teamDelayTimer = new System.Windows.Forms.Timer();
                _teamDelayTimer.Interval = Math.Max(1000, delayMs);
                _teamDelayTimer.Tick += delegate
                {
                    try
                    {
                        if (_teamDelayTimer != null)
                        {
                            _teamDelayTimer.Stop();
                            _teamDelayTimer.Dispose();
                            _teamDelayTimer = null;
                        }
                    }
                    catch { }
                    _startupPriority = false;
                    List<PlayerEntry> f = _pendingFriendly;
                    List<PlayerEntry> e = _pendingEnemy;
                    if (f == null || e == null) return;
                    Program.RunLog("startup delay over, load other players");
                    StartTeamPowerLoad(f, e);
                };
                _teamDelayTimer.Start();
            }
            catch
            {
                _startupPriority = false;
                if (_pendingFriendly != null && _pendingEnemy != null) StartTeamPowerLoad(_pendingFriendly, _pendingEnemy);
            }
        }

        private void LoadTeamPowerManual()
        {
            if (_friendly == null || _friendly.Count == 0)
            {
                DarkMessageBox.Show(this, "还没有选中战斗，请先扫描回放并选择一场。", "查询本场效率");
                return;
            }
            Program.RunLog("manual team power load");
            StartTeamPowerLoad(_friendly, _enemy == null ? new List<PlayerEntry>() : _enemy);
        }


        private void StartTeamPowerLoad(List<PlayerEntry> friendly, List<PlayerEntry> enemy)
        {
            try
            {
                _teamPowerToken++;
                int token = _teamPowerToken;
                _teamPowerPending = 0;
                List<PlayerEntry> all = new List<PlayerEntry>();
                foreach (PlayerEntry p in friendly) if (p != null && !string.IsNullOrEmpty(p.Name)) all.Add(p);
                foreach (PlayerEntry p in enemy) if (p != null && !string.IsNullOrEmpty(p.Name)) all.Add(p);
                if (all.Count == 0) return;
                _teamPowerPending = all.Count;
                foreach (PlayerEntry p in all)
                {
                    OujPowerService.Request(p.Name, p.AccountId, delegate(string nick, int power)
                    {
                        try
                        {
                            BeginInvoke((MethodInvoker)delegate
                            {
                                if (IsDisposed || token != _teamPowerToken) return;
                                if (_teamPowerPending > 0) _teamPowerPending--;
                                _teamListA.Invalidate();
                                _teamListB.Invalidate();
                                if (_teamPowerPending == 0) FinishTeamPowerSort(token);
                            });
                        }
                        catch { }
                    });
                }
            }
            catch { }
        }

        private void FinishTeamPowerSort(int token)
        {
            if (IsDisposed || token != _teamPowerToken) return;
            Comparison<PlayerEntry> cmp = delegate(PlayerEntry a, PlayerEntry c)
            {
                int ba = a.Banned ? 0 : 1;
                int bd = c.Banned ? 0 : 1;
                if (ba != bd) return ba - bd;
                int pa = OujValue(a.Name);
                int pc = OujValue(c.Name);
                if (pa != pc)
                {
                    if (pa < 0) return 1;
                    if (pc < 0) return -1;
                    return pc - pa;
                }
                int la = a.Stats != null ? a.Stats.Power : -1;
                int lc = c.Stats != null ? c.Stats.Power : -1;
                if (la != lc) return lc - la;
                return string.Compare(a.Name, c.Name, StringComparison.OrdinalIgnoreCase);
            };
            _friendly.Sort(cmp);
            _enemy.Sort(cmp);
            _teamListA.SetRows(_friendly);
            _teamListB.SetRows(_enemy);
            Program.RunLog("team power sorted ouj cursor=" + token);
        }
        private void ShowPlayerTip(PlayerEntry p, Point screen)
        {
            if (p == null) return;
            try
            {
                if (_playerTip == null || _playerTipFor != p)
                {
                    HidePlayerTip();
                    _playerTip = new PlayerTipForm(p);
                    _playerTipFor = p;
                    _playerTip.Show(this);
                }
                _playerTip.PositionAt(screen);
            }
            catch (Exception ex) { Program.DiagLog("tip show failed: " + ex.Message); }
        }

        private void HidePlayerTip()
        {
            try
            {
                if (_playerTip != null)
                {
                    _playerTip.Hide();
                    _playerTip.Close();
                }
            }
            catch { }
            _playerTip = null;
            _playerTipFor = null;
        }

        private void ShowPlayerInfo(PlayerEntry p)
        {            if (p == null) return;
            BattleRecord b = CurrentBattle();
            string side = "";
            if (b != null && b.RecorderTeam > 0 && p.Team > 0)
                side = p.Team == b.RecorderTeam ? "我方" : "敌方";
            string accountId = p.AccountId;
            if (string.IsNullOrEmpty(accountId) && !string.IsNullOrEmpty(p.Name))
            {
                string resolved;
                if (_accountByNick.TryGetValue(p.Name, out resolved)) accountId = resolved;
            }
            using (PlayerInfoForm dlg = new PlayerInfoForm(p, side, accountId))
            {
                dlg.ShowDialog(this);
            }
        }

        /// <summary>玩家显示信息以最新一场回放为准（例如军团：以最后出现的回放为准，退团后显示“—”）。</summary>
        private void ApplyLatestPlayerInfo()
        {
            if (_all == null || _all.Count == 0) return;
            List<BattleRecord> sorted = new List<BattleRecord>(_all);
            sorted.Sort(delegate(BattleRecord a, BattleRecord b)
            {
                return b.Time.CompareTo(a.Time);
            });
            Dictionary<string, string> byAccount = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> byNick = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seenAccount = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> seenNick = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (BattleRecord b in sorted)
            {
                if (b == null || b.Players == null) continue;
                foreach (PlayerEntry p in b.Players)
                {
                    if (p == null) continue;
                    string clan = p.Clan == null ? "" : p.Clan;
                    if (!string.IsNullOrEmpty(p.AccountId) && seenAccount.Add(p.AccountId))
                    {
                        byAccount[p.AccountId] = clan;
                    }
                    if (!string.IsNullOrEmpty(p.Name) && seenNick.Add(p.Name))
                    {
                        byNick[p.Name] = clan;
                    }
                }
            }
            foreach (BattleRecord b in _all)
            {
                if (b == null || b.Players == null) continue;
                foreach (PlayerEntry p in b.Players)
                {
                    if (p == null) continue;
                    string clan = null;
                    if (!string.IsNullOrEmpty(p.AccountId) && byAccount.TryGetValue(p.AccountId, out clan)) { }
                    else if (!string.IsNullOrEmpty(p.Name) && byNick.TryGetValue(p.Name, out clan)) { }
                    if (clan != null) p.Clan = clan;
                }
            }
        }
        /// <summary>跨回放补全缺失的账号ID / 军团 / 车辆（不联网）。</summary>
        private void BackfillPlayerData()
        {
            Dictionary<string, AccountSearchResult> official = LoadAccountCache();
            if (_all == null || _all.Count == 0) return;
            Dictionary<string, string> idByName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> clanByName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> tankByName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> tankRawByName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            List<BattleRecord> sorted = new List<BattleRecord>(_all);
            sorted.Sort(delegate(BattleRecord a, BattleRecord b) { return b.Time.CompareTo(a.Time); });
            foreach (BattleRecord b in sorted)
            {
                if (b == null || b.Players == null) continue;
                foreach (PlayerEntry p in b.Players)
                {
                    if (p == null || string.IsNullOrEmpty(p.Name)) continue;
                    if (!string.IsNullOrEmpty(p.AccountId) && !idByName.ContainsKey(p.Name)) idByName[p.Name] = p.AccountId;
                    if (!string.IsNullOrEmpty(p.Clan) && !clanByName.ContainsKey(p.Name)) clanByName[p.Name] = p.Clan;
                    if (!string.IsNullOrEmpty(p.Tank) && !tankByName.ContainsKey(p.Name)) tankByName[p.Name] = p.Tank;
                    if (!string.IsNullOrEmpty(p.TankRaw) && !tankRawByName.ContainsKey(p.Name)) tankRawByName[p.Name] = p.TankRaw;
                }
            }
            int idFilled = 0, clanFilled = 0, tankFilled = 0;
            foreach (BattleRecord b in _all)
            {
                if (b == null || b.Players == null) continue;
                foreach (PlayerEntry p in b.Players)
                {
                    if (p == null || string.IsNullOrEmpty(p.Name)) continue;
                    if (string.IsNullOrEmpty(p.AccountId))
                    {
                        string id;
                        if (idByName.TryGetValue(p.Name, out id)) { p.AccountId = id; idFilled++; }
                        AccountSearchResult off;
                        if (string.IsNullOrEmpty(p.AccountId) && official.TryGetValue(p.Name, out off) && off != null && !string.IsNullOrEmpty(off.Id)) { p.AccountId = off.Id; idFilled++; }
                    }
                    if (string.IsNullOrEmpty(p.Clan))
                    {
                        string clan;
                        if (clanByName.TryGetValue(p.Name, out clan)) { p.Clan = clan; clanFilled++; }
                        AccountSearchResult off2;
                        if (string.IsNullOrEmpty(p.Clan) && official.TryGetValue(p.Name, out off2) && off2 != null && !string.IsNullOrEmpty(off2.ClanTag)) { p.Clan = off2.ClanTag; clanFilled++; }
                    }
                    if (string.IsNullOrEmpty(p.Tank))
                    {
                        string tank;
                        if (tankByName.TryGetValue(p.Name, out tank)) p.Tank = tank;
                        string raw;
                        if (string.IsNullOrEmpty(p.TankRaw) && tankRawByName.TryGetValue(p.Name, out raw)) p.TankRaw = raw;
                        if (!string.IsNullOrEmpty(p.Tank) || !string.IsNullOrEmpty(p.TankRaw)) tankFilled++;
                    }
                }
            }
            Program.RunLog(string.Format("backfill players id={0} clan={1} tank={2}", idFilled, clanFilled, tankFilled));
        }

        private string AccountCachePath()
        {
            try { return Path.Combine(Program.DataDir(), "player_accounts.tsv"); } catch { return null; }
        }

        private Dictionary<string, AccountSearchResult> LoadAccountCache()
        {
            Dictionary<string, AccountSearchResult> map = new Dictionary<string, AccountSearchResult>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string p = AccountCachePath();
                if (p == null || !File.Exists(p)) return map;
                foreach (string line in File.ReadAllLines(p, Encoding.UTF8))
                {
                    string[] parts = line.Split('\t');
                    if (parts.Length < 2 || string.IsNullOrEmpty(parts[0]) || string.IsNullOrEmpty(parts[1])) continue;
                    AccountSearchResult r = new AccountSearchResult();
                    r.Id = parts[1].Trim();
                    r.ClanTag = parts.Length > 2 ? parts[2] : "";
                    map[parts[0]] = r;
                }
            }
            catch { }
            return map;
        }

        private void SaveAccountCache(Dictionary<string, AccountSearchResult> map)
        {
            try
            {
                string p = AccountCachePath();
                if (p == null) return;
                if (map.Count > 5000) return;
                StringBuilder sb = new StringBuilder();
                foreach (KeyValuePair<string, AccountSearchResult> kv in map)
                {
                    if (kv.Value == null) continue;
                    string name = (kv.Key ?? "").Replace("\t", " ").Replace("\r", " ").Replace("\n", " ");
                    string clan = (kv.Value.ClanTag ?? "").Replace("\t", " ").Replace("\r", " ").Replace("\n", " ");
                    sb.Append(name).Append('\t').Append(kv.Value.Id).Append('\t').Append(clan).Append("\r\n");
                }
                File.WriteAllText(p, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        /// <summary>用官网 accounts 搜索补齐回放中缺失的账号ID/军团（带本地缓存、串行限速）。</summary>
        private void StartOfficialAccountBackfill()
        {
            if (_accountBackfillRunning || _all == null) return;
            Dictionary<string, AccountSearchResult> cache = LoadAccountCache();
            List<string> missing = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (BattleRecord b in _all)
            {
                if (b == null || b.Players == null) continue;
                foreach (PlayerEntry p in b.Players)
                {
                    if (p == null || string.IsNullOrEmpty(p.Name)) continue;
                    if (!string.IsNullOrEmpty(p.AccountId) || cache.ContainsKey(p.Name)) continue;
                    if (seen.Add(p.Name)) missing.Add(p.Name);
                }
            }
            if (missing.Count == 0) return;
            _accountBackfillRunning = true;
            Program.RunLog("account backfill start missing=" + missing.Count);
            Thread th = new Thread(delegate()
            {
                int added = 0;
                int limit = Math.Min(missing.Count, 300);
                for (int i = 0; i < limit; i++)
                {
                    string name = missing[i];
                    try
                    {
                        AccountSearchResult r = OfficialAccountSearch.Find(name);
                        if (r != null && !string.IsNullOrEmpty(r.Id))
                        {
                            lock (_accountCacheLock)
                            {
                                cache[name] = r;
                                SaveAccountCache(cache);
                            }
                            added++;
                        }
                    }
                    catch { }
                    try { Thread.Sleep(1100); } catch { }
                }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _accountBackfillRunning = false;
                        if (IsDisposed) return;
                        BackfillPlayerData();
                        BuildPlayerIndex();
                        ApplyLatestPlayerInfo();
                        LocalBattleStore.Records = _all;
                        BackfillPlayerData();
                        ApplyFilter();
                        UpdateStats();
                        SetSidebarStatus("已按官网补全账号ID：" + added + " 个", false);
                        Program.RunLog("account backfill done added=" + added + " requested=" + limit);
                    });
                }
                catch { _accountBackfillRunning = false; }
            });
            th.IsBackground = true;
            th.Name = "account-backfill";
            th.Start();
        }

        private void BuildPlayerIndex()
        {
            _clanByNick.Clear();
            _powerSum.Clear();
            _powerCount.Clear();
            foreach (BattleRecord b in _all)
            {
                if (b == null || b.Players == null) continue;
                foreach (PlayerEntry p in b.Players)
                {
                    if (p == null || string.IsNullOrEmpty(p.Name)) continue;
                    try
                    {
                        if (!string.IsNullOrEmpty(p.Clan))
                        {
                            _clanByNick[p.Name] = p.Clan;
                            Dictionary<string, ClanMember> members;
                            if (!_clanMembers.TryGetValue(p.Clan, out members))
                            {
                                members = new Dictionary<string, ClanMember>(StringComparer.OrdinalIgnoreCase);
                                _clanMembers[p.Clan] = members;
                            }
                            ClanMember cm;
                            if (!members.TryGetValue(p.Name, out cm))
                            {
                                cm = new ClanMember();
                                cm.Name = p.Name;
                                members[p.Name] = cm;
                            }
                            if (string.IsNullOrEmpty(cm.AccountId)) cm.AccountId = p.AccountId;
                            if (p.Stats != null) { cm.Battles++; cm.PowerSum += p.Stats.Power; }
                        }
                        if (p.Stats != null)
                        {
                            double sum;
                            int cnt;
                            _powerSum.TryGetValue(p.Name, out sum);
                            _powerCount.TryGetValue(p.Name, out cnt);
                            _powerSum[p.Name] = sum + p.Stats.Power;
                            _powerCount[p.Name] = cnt + 1;
                        }
                    }
                    catch { }
                }
            }
            Program.RunLog("player index clan=" + _clanByNick.Count + " power=" + _powerCount.Count);
        }

        private void ShowBanBatch(BanInfo ban)
        {
            if (ban == null) return;
            List<BanInfo> list = _bans.GetByDay(ban.Day);
            List<BanRow> rows = new List<BanRow>(list.Count);
            foreach (BanInfo bi in list)
            {
                BanRow row = new BanRow();
                row.Ban = bi;
                string clan;
                if (_clanByNick.TryGetValue(bi.Nickname, out clan)) row.Clan = clan;
                if (string.IsNullOrEmpty(row.Clan)) row.Clan = PlayerClanService.Cached(bi.Nickname);
                double sum;
                int cnt;
                if (_powerSum.TryGetValue(bi.Nickname, out sum) && _powerCount.TryGetValue(bi.Nickname, out cnt) && cnt > 0)
                    row.Power = (int)Math.Round(sum / cnt);
                rows.Add(row);
            }
            rows.Sort(delegate(BanRow a, BanRow c)
            {
                if (a.Power != c.Power)
                {
                    if (a.Power < 0) return 1;
                    if (c.Power < 0) return -1;
                    return c.Power - a.Power;
                }
                return string.Compare(a.Ban.Nickname, c.Ban.Nickname, StringComparison.OrdinalIgnoreCase);
            });
            Program.RunLog("open ban batch day=" + ban.Day + " count=" + rows.Count);
            using (BanBatchForm dlg = new BanBatchForm(ban, rows, null, _bans.LatestDay))
            {
                dlg.ShowDialog(this);
            }
        }

        private void ShowBoxPreview()
        {
            Program.RunLog("box preview open all=" + (_all == null ? 0 : _all.Count));
            if (_all == null || _all.Count == 0)
            {
                DarkMessageBox.Show(this, "还没有扫描到回放，请先扫描。", "NGA盒子效率");
                return;
            }
            try
            {
                using (BoxPreviewForm dlg = new BoxPreviewForm(_all))
                {
                    dlg.ShowDialog(this);
                }
            }
            catch (Exception ex)
            {
                Program.RunLog("box preview error: " + ex);
                DarkMessageBox.Show(this, "打开盒子效率窗口失败：" + ex.Message, "NGA盒子效率");
            }
        }
        private void ShowPlayerLookup()
        {
            using (PlayerLookupForm dlg = new PlayerLookupForm(_bans))
            {
                dlg.ShowDialog(this);
            }
        }
        private void ShowBanStats()
        {
            if (_all.Count == 0)
            {
                DarkMessageBox.Show(this, "还没有扫描到回放，请先点「重新扫描」。", "封禁名单统计");
                return;
            }
            using (BanStatsForm dlg = new BanStatsForm(_all,
                delegate { CheckBanUpdate(); },
                delegate { ImportBans(); },
                delegate { OpenExternal(BanUpdater.ListUrl); }, _bans))
            {
                dlg.ShowDialog(this);
            }
        }
        private void ShowMyAccount()
        {
            List<RecStats> recs = CollectRecorders();
            Program.DiagLog("my account recorders=" + recs.Count);
            if (recs.Count == 0)
            {
                DarkMessageBox.Show(this, "还没有扫描到回放，请先点「重新扫描」。", "我的账号");
                return;
            }
            RecStats target = recs[0];
            if (recs.Count > 1)
            {
                using (AccountChooserForm dlg = new AccountChooserForm(recs))
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    target = dlg.Selected;
                }
            }
            using (MyAccountForm dlg = new MyAccountForm(target.Name, target.AccountId, target.Clan, target.Count, target.Wins))
            {
                dlg.ShowDialog(this);
            }
        }

        private List<RecStats> CollectRecorders()
        {
            Dictionary<string, RecStats> map = new Dictionary<string, RecStats>(StringComparer.OrdinalIgnoreCase);
            foreach (BattleRecord b in _all)
            {
                if (b == null || string.IsNullOrEmpty(b.RecorderName)) continue;
                RecStats r;
                if (!map.TryGetValue(b.RecorderName, out r))
                {
                    r = new RecStats();
                    r.Name = b.RecorderName;
                    map[b.RecorderName] = r;
                }
                r.Count++;
                if (b.Result == "胜利") r.Wins++;
                if (!string.IsNullOrEmpty(b.RecorderTank)) r.Tank = b.RecorderTank;
                if (string.IsNullOrEmpty(r.AccountId) || string.IsNullOrEmpty(r.Clan))
                {
                    foreach (PlayerEntry p in b.Players)
                    {
                        if (p == null) continue;
                        if (!string.Equals(p.Name, b.RecorderName, StringComparison.OrdinalIgnoreCase)) continue;
                        if (string.IsNullOrEmpty(r.AccountId)) r.AccountId = p.AccountId;
                        if (string.IsNullOrEmpty(r.Clan)) r.Clan = p.Clan;
                        break;
                    }
                }
            }
            List<RecStats> list = new List<RecStats>(map.Values);
            list.Sort(delegate(RecStats a, RecStats c) { return c.Count.CompareTo(a.Count); });
            return list;
        }

        private void OpenAccountInfo(RecStats r)
        {
            if (r == null) return;
            PlayerEntry pe = new PlayerEntry();
            pe.Name = r.Name;
            pe.Clan = r.Clan;
            pe.Tank = r.Tank;
            pe.AccountId = r.AccountId;
            pe.Team = 1;
            pe.IsSelf = true;
            BanInfo ban;
            bool byAcc;
            if (_bans.TryMatch(pe.Name, pe.AccountId, out ban, out byAcc))
            {
                pe.Ban = ban;
                pe.MatchedByAccount = byAcc;
            }
            string accountId = r.AccountId;
            if (string.IsNullOrEmpty(accountId) && !string.IsNullOrEmpty(r.Name))
            {
                string resolved;
                if (_accountByNick.TryGetValue(r.Name, out resolved)) accountId = resolved;
            }
            double rate = r.Count > 0 ? r.Wins * 100.0 / r.Count : 0;
            string extra = string.Format("录制 {0} 场 · 胜率 {1:0.0}%", r.Count, rate);
            Program.DiagLog("open account info name=" + r.Name + " acc=" + (accountId ?? "") + " count=" + r.Count);
            using (PlayerInfoForm dlg = new PlayerInfoForm(pe, "我的账号", accountId ?? "", extra, true))
            {
                dlg.ShowDialog(this);
            }
        }

        private void CopyBannedOfBattle()
        {
            BattleRecord b = CurrentBattle();
            if (b == null) return;
            List<string> lines = new List<string>();
            foreach (PlayerEntry p in b.Players)
            {
                if (!p.Banned) continue;
                lines.Add(string.Format("{0}\t{1}\t{2}\t{3}\t{4}",
                    p.Name,
                    p.Ban.Reason,
                    p.Ban.Duration,
                    p.Ban.Day,
                    p.MatchedByAccount ? "账号ID" : "昵称"));
            }
            if (lines.Count == 0)
            {
                _bottomInfo.Sub = "本场没有封号玩家";
                _bottomInfo.Invalidate();
                return;
            }
            try
            {
                Clipboard.SetText(string.Join("\r\n", lines.ToArray()));
                _bottomInfo.Sub = string.Format("已复制本场 {0} 名封号玩家", lines.Count);
                _bottomInfo.Invalidate();
            }
            catch { }
        }

        private void ImportBans()
        {
            using (ImportForm dlg = new ImportForm())
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                List<string> names = dlg.Nicknames;
                if (names == null || names.Count == 0) return;
                int added;
                int skipped;
                try
                {
                    _bans.Import(names, out added, out skipped);
                }
                catch (Exception ex)
                {
                    DarkMessageBox.Show(this, "导入失败：" + ex.Message, "错误");
                    return;
                }
                ApplyBans();
                ApplyFilter();
                UpdateStats();
                DarkMessageBox.Show(this, string.Format("导入完成。\r\n\r\n新增：{0} 个昵称\r\n已存在/忽略：{1} 个", added, skipped), "导入封号名单");
            }
        }

        private void UpdateBanDatabase()
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "选择新版封号库 bans.db";
                dlg.Filter = "封号库 (*.db;*.sqlite;*.db3)|*.db;*.sqlite;*.db3|所有文件 (*.*)|*.*";
                try { dlg.InitialDirectory = @"D:\World_of_Tanks_CN\挂狗监视器"; }
                catch { }
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                Cursor previous = Cursor;
                Cursor = Cursors.WaitCursor;
                try
                {
                    List<BanDbRow> rows = SqliteBanReader.Read(dlg.FileName);
                    if (rows.Count == 0)
                    {
                        DarkMessageBox.Show(this, "没有从该文件里读到封号记录。", "更新封号库");
                        return;
                    }
                    StringBuilder sb = new StringBuilder();
                    sb.Append("nickname\treason\tduration\tday\twgid\tcount\r\n");
                    foreach (BanDbRow row in rows)
                    {
                        sb.Append(row.Nickname).Append('\t')
                          .Append(row.Reason).Append('\t')
                          .Append(row.Duration).Append('\t')
                          .Append(row.Day).Append('\t')
                          .Append(row.Wgid).Append('\t')
                          .Append(row.Count).Append("\r\n");
                    }
                    string storePath = Path.Combine(_exeDir, "bans_import.tsv");
                    File.WriteAllText(storePath, sb.ToString(), new UTF8Encoding(false));
                    _bans.BulkStorePath = storePath;
                    _bans.Load();
                    ApplyBans();
                    ApplyFilter();
                    UpdateStats();
                    Program.DiagLog("ban db updated rows=" + rows.Count + " total=" + _bans.Count);
                    DarkMessageBox.Show(this, string.Format(
                        "封号库更新完成。\r\n\r\n导入记录：{0:N0} 条\r\n封号库昵称：{1:N0} 个\r\n最新封禁日期：{2}\r\n\r\n（已保存到程序目录 bans_import.tsv，下次启动仍生效）",
                        rows.Count, _bans.Count, string.IsNullOrEmpty(_bans.LatestDay) ? "—" : _bans.LatestDay), "更新封号库");
                }
                catch (DllNotFoundException)
                {
                    DarkMessageBox.Show(this, "系统缺少 winsqlite3.dll（Windows 10/11 自带），无法读取 bans.db。\r\n可以改用「导入封号名单」粘贴昵称文本。", "更新封号库");
                }
                catch (Exception ex)
                {
                    DarkMessageBox.Show(this, "读取封号库失败：" + ex.Message, "更新封号库");
                }
                finally
                {
                    Cursor = previous;
                }
            }
        }

        private void SetupTrayIcon()
        {
            try
            {
                _tray = new NotifyIcon();
                Icon ico = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (ico != null) _tray.Icon = ico;
                _tray.Text = "WOT战绩查询器";
                ContextMenuStrip menu = new ContextMenuStrip();
                menu.Renderer = new ToolStripProfessionalRenderer(new TrayMenuColors());
                menu.BackColor = Theme.CardBg;
                menu.ForeColor = Theme.TextPrimary;
                ToolStripMenuItem miShow = new ToolStripMenuItem("显示主窗口");
                miShow.Click += delegate { ShowFromTray(); };
                ToolStripMenuItem miAccount = new ToolStripMenuItem("我的账号");
                miAccount.Click += delegate { ShowFromTray(); ShowMyAccount(); };
                ToolStripMenuItem miExit = new ToolStripMenuItem("退出");
                miExit.Click += delegate { Close(); };
                menu.Items.Add(miShow);
                menu.Items.Add(miAccount);
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(miExit);
                _tray.ContextMenuStrip = menu;
                _tray.DoubleClick += delegate { ShowFromTray(); };
                _tray.Visible = true;
            }
            catch { }
        }

        private void ShowFromTray()
        {
            try
            {
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                Show();
                Activate();
                BringToFront();
            }
            catch { }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try
            {
                if (_tray != null)
                {
                    _tray.Visible = false;
                    _tray.Dispose();
                    _tray = null;
                }
            }
            catch { }
            base.OnFormClosed(e);
        }

        private sealed class TrayMenuColors : ProfessionalColorTable
        {
            public override Color MenuItemSelected { get { return Theme.RowHover; } }
            public override Color MenuItemSelectedGradientBegin { get { return Theme.RowHover; } }
            public override Color MenuItemSelectedGradientEnd { get { return Theme.RowHover; } }
            public override Color MenuItemBorder { get { return Theme.CardBorder; } }
            public override Color MenuBorder { get { return Theme.CardBorder; } }
            public override Color ToolStripDropDownBackground { get { return Theme.CardBg; } }
            public override Color ImageMarginGradientBegin { get { return Theme.CardBg; } }
            public override Color ImageMarginGradientMiddle { get { return Theme.CardBg; } }
            public override Color ImageMarginGradientEnd { get { return Theme.CardBg; } }
            public override Color SeparatorDark { get { return Theme.CardBorder; } }
            public override Color SeparatorLight { get { return Theme.CardBorder; } }
        }

        private void OpenExternal(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception ex) { Program.DiagLog("open url failed: " + ex.Message); }
        }

        private void SetSidebarStatus(string text, bool warn)
        {
            try
            {
                if (_sidebar == null) return;
                _sidebar.StatusText = text == null ? "" : text;
                _sidebar.StatusWarn = warn;
                _sidebar.Invalidate();
            }
            catch { }
        }

        private void CheckBanUpdate()
        {
            if (_banChecking) return;
            _banChecking = true;
            SetSidebarStatus("正在检查官网封禁名单…", false);
            Thread th = new Thread(delegate()
            {
                string msg;
                int added = 0;
                bool changed = false;
                try { changed = BanUpdater.CheckAndUpdate(_bans, true, out msg, out added); }
                catch (Exception ex) { msg = "检查失败：" + ex.Message; }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _banChecking = false;
                        if (changed)
                        {
                            ApplyBans();
                            ApplyFilter();
                            UpdateStats();
                            SetSidebarStatus("封禁名单已更新：+" + added + " 条", false);
                        }
                        else if (msg.IndexOf("已是最新", StringComparison.Ordinal) >= 0
                              || msg.IndexOf("抓取失败", StringComparison.Ordinal) < 0)
                        {
                            SetSidebarStatus("封禁名单：" + (msg.IndexOf("已是最新", StringComparison.Ordinal) >= 0 ? "已是最新" : "检查完成"), false);
                        }
                        else
                        {
                            SetSidebarStatus("封禁名单抓取失败（可手动重试）", true);
                        }
                        UpdateBottomInfo(CurrentBattle());
                        DarkMessageBox.Show(this, msg, "封禁名单更新");
                    });
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }

        private void StartAutoBanCheck()
        {
            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
            t.Interval = 12000;
            t.Tick += delegate
            {
                t.Stop();
                t.Dispose();
                if (Environment.GetEnvironmentVariable("WOTBM_NO_AUTO_BAN") == "1") return;
                AutoBanCheck();
            };
            t.Start();
        }

        private void AutoBanCheck()
        {
            Thread th = new Thread(delegate()
            {
                string msg;
                int added;
                bool changed = false;
                try { changed = BanUpdater.CheckAndUpdate(_bans, false, out msg, out added); }
                catch (Exception ex) { Program.DiagLog("ban auto check error: " + ex.Message); return; }
                Program.DiagLog("ban auto check: " + msg);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        if (changed)
                        {
                            ApplyBans();
                            ApplyFilter();
                            UpdateStats();
                            SetSidebarStatus("封禁名单已更新：+" + added + " 条", false);
                            if (_tray != null) _tray.ShowBalloonTip(5000, "封禁名单已更新", msg, ToolTipIcon.Info);
                        }
                        else if (msg.IndexOf("已是最新", StringComparison.Ordinal) >= 0)
                        {
                            SetSidebarStatus("封号库最新：" + (_bans.LatestDay ?? "—"), false);
                        }
                        else
                        {
                            // 自动检查失败不打扰用户；只有手动检查才会弹结果
                            SetSidebarStatus("封号库最新：" + (_bans.LatestDay ?? "—"), false);
                        }
                    });
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }

        private void ExportHits()
        {
            List<BattleRecord> hits = new List<BattleRecord>();
            foreach (BattleRecord b in _all) if (b.BannedCount > 0) hits.Add(b);
            if (hits.Count == 0)
            {
                DarkMessageBox.Show(this, "还没有可导出的命中记录，请先扫描回放。", "提示");
                return;
            }
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Title = "导出命中记录";
                dlg.Filter = "CSV 文件 (*.csv)|*.csv|所有文件 (*.*)|*.*";
                dlg.FileName = "封号匹配_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".csv";
                try { dlg.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Desktop); }
                catch { }
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("战斗时间,地图,模式,结果,昵称,军团,坦克,账号ID,封禁原因,封禁时长,封禁日期,匹配方式");
                foreach (BattleRecord b in hits)
                {
                    foreach (PlayerEntry p in b.Players)
                    {
                        if (!p.Banned) continue;
                        sb.AppendLine(string.Join(",", new string[]
                        {
                            Csv(b.FullTimeText), Csv(b.MapDisplay), Csv(b.Mode), Csv(b.Result),
                            Csv(p.Name), Csv(p.Clan), Csv(p.Tank), Csv(p.AccountId),
                            Csv(p.Ban.Reason), Csv(p.Ban.Duration), Csv(p.Ban.Day),
                            Csv(p.MatchedByAccount ? "账号ID" : "昵称")
                        }));
                    }
                }
                try
                {
                    File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
                    DarkMessageBox.Show(this, "已导出：" + dlg.FileName, "导出完成");
                }
                catch (Exception ex)
                {
                    DarkMessageBox.Show(this, "导出失败：" + ex.Message, "错误");
                }
            }
        }

        private static string Csv(string s)
        {
            if (s == null) return "";
            if (s.IndexOfAny(new char[] { ',', '"', '\r', '\n' }) >= 0)
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        private void ShowAbout()
        {
            using (AboutForm dlg = new AboutForm(_bans.Count, _bans.LatestDay, _bans.UserStoreCount, _replayDir))
            {
                dlg.ShowDialog(this);
            }
        }
    }

    // -------------------------------------------------------------------- dialogs

    public sealed class ImportForm : Form
    {
        public List<string> Nicknames = new List<string>();
        private TextBox _input;
        private Label _countLabel;

        public ImportForm()
        {
            SuspendLayout();
            Text = "导入封号名单";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.WindowBg;
            ClientSize = new Size(Theme.S(660), Theme.S(470));
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = Theme.Cached(9.5f);

            Label hint = new Label();
            hint.Text = "每行一个昵称即可。可直接从官方封禁公告网页复制昵称粘贴进来，也可以选择文本文件载入。\r\n程序会自动跳过空行、序号、表头等无关内容；重复昵称会被忽略。";
            hint.AutoSize = false;
            hint.Location = new Point(Theme.S(20), Theme.S(16));
            hint.Size = new Size(Theme.S(620), Theme.S(50));
            hint.ForeColor = Theme.TextSecondary;
            hint.Font = Theme.Cached(9f);

            _input = new TextBox();
            _input.Multiline = true;
            _input.ScrollBars = ScrollBars.Vertical;
            _input.AcceptsReturn = true;
            _input.Location = new Point(Theme.S(20), Theme.S(72));
            _input.Size = new Size(Theme.S(620), Theme.S(280));
            _input.BackColor = Theme.CardBgAlt;
            _input.ForeColor = Theme.TextPrimary;
            _input.BorderStyle = BorderStyle.None;
            _input.Font = Theme.Cached(9.5f);
            _input.TextChanged += delegate { UpdateCount(); };

            _countLabel = new Label();
            _countLabel.AutoSize = true;
            _countLabel.Location = new Point(Theme.S(20), Theme.S(368));
            _countLabel.ForeColor = Theme.TextMuted;
            _countLabel.Text = "识别到 0 个昵称";

            FlatButton btnFile = new FlatButton();
            btnFile.Text = "从文本文件载入…";
            btnFile.Size = new Size(Theme.S(160), Theme.S(32));
            btnFile.Location = new Point(Theme.S(20), Theme.S(410));
            btnFile.Click += delegate { LoadFromFile(); };

            FlatButton btnOk = new FlatButton();
            btnOk.Primary = true;
            btnOk.Text = "导入";
            btnOk.Size = new Size(Theme.S(100), Theme.S(32));
            btnOk.Location = new Point(Theme.S(430), Theme.S(410));
            btnOk.Click += delegate { DoImport(); };

            FlatButton btnCancel = new FlatButton();
            btnCancel.Text = "取消";
            btnCancel.Size = new Size(Theme.S(94), Theme.S(32));
            btnCancel.Location = new Point(Theme.S(546), Theme.S(410));
            btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };

            Controls.Add(hint);
            Controls.Add(_input);
            Controls.Add(_countLabel);
            Controls.Add(btnFile);
            Controls.Add(btnOk);
            Controls.Add(btnCancel);
            Shown += delegate { Native.DarkTitleBar(this); Program.EnableEscClose(this); };
            ResumeLayout(false);
        }

        private void UpdateCount()
        {
            int ignored;
            List<string> names = NicknameImporter.ParseNames(_input.Text, out ignored);
            _countLabel.Text = string.Format("识别到 {0} 个昵称", names.Count);
        }

        private void LoadFromFile()
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "选择封号名单文本文件";
                dlg.Filter = "文本名单 (*.txt;*.csv;*.log)|*.txt;*.csv;*.log|所有文件 (*.*)|*.*";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try { _input.Text = NicknameImporter.ReadTextFileAuto(dlg.FileName); }
                catch (Exception ex) { DarkMessageBox.Show(this, "读取文件失败：" + ex.Message, "错误"); }
            }
        }

        private void DoImport()
        {
            int ignored;
            List<string> names = NicknameImporter.ParseNames(_input.Text, out ignored);
            if (names.Count == 0)
            {
                DarkMessageBox.Show(this, "没有识别到昵称，请检查粘贴内容。", "提示");
                return;
            }
            Nicknames = names;
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    /// <summary>双击玩家后的玩家信息卡：本场信息 + 官方/偶游查询入口。</summary>
    /// <summary>极简 xlsx 导出（不依赖 Office / Excel Interop）。</summary>
    public static class XlsxWriter
    {
        public static void Write(string path, string sheetName, List<string[]> rows)
        {
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                WriteEntry(zip, "[Content_Types].xml",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
                    + "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
                    + "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>"
                    + "<Default Extension=\"xml\" ContentType=\"application/xml\"/>"
                    + "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>"
                    + "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>"
                    + "</Types>");
                WriteEntry(zip, "_rels/.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
                    + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                    + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>"
                    + "</Relationships>");
                WriteEntry(zip, "xl/workbook.xml",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
                    + "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">"
                    + "<sheets><sheet name=\"" + EscapeXml(sheetName) + "\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
                WriteEntry(zip, "xl/_rels/workbook.xml.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>"
                    + "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                    + "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>"
                    + "</Relationships>");
                WriteEntry(zip, "xl/worksheets/sheet1.xml", BuildSheet(rows));
            }
        }

        private static void WriteEntry(ZipArchive zip, string name, string content)
        {
            ZipArchiveEntry e = zip.CreateEntry(name, CompressionLevel.Optimal);
            using (Stream s = e.Open())
            {
                byte[] b = new UTF8Encoding(false).GetBytes(content);
                s.Write(b, 0, b.Length);
            }
        }

        private static string BuildSheet(List<string[]> rows)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
            sb.Append("<sheetData>");
            for (int r = 0; r < rows.Count; r++)
            {
                string[] row = rows[r];
                sb.Append("<row r=\"").Append(r + 1).Append("\">");
                for (int c = 0; c < row.Length; c++)
                {
                    sb.Append("<c r=\"").Append(CellName(c)).Append(r + 1).Append("\" t=\"inlineStr\"><is><t xml:space=\"preserve\">")
                      .Append(EscapeXml(row[c])).Append("</t></is></c>");
                }
                sb.Append("</row>");
            }
            sb.Append("</sheetData></worksheet>");
            return sb.ToString();
        }

        private static string CellName(int c)
        {
            int n = c + 1;
            string s = "";
            while (n > 0)
            {
                int m = (n - 1) % 26;
                s = (char)('A' + m) + s;
                n = (n - 1) / 26;
            }
            return s;
        }

        private static string EscapeXml(string s)
        {
            if (s == null) return "";
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        }
    }

    /// <summary>用官方社区玩家页补全玩家军团（逐人浏览器渲染，结果缓存）。</summary>
    public static class PlayerClanService
    {
        public static string CacheFile = "";
        private static Dictionary<string, string> _cache;
        private static readonly object Sync = new object();

        private static Dictionary<string, string> Cache()
        {
            lock (Sync)
            {
                if (_cache != null) return _cache;
                _cache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    if (!string.IsNullOrEmpty(CacheFile) && File.Exists(CacheFile))
                    {
                        foreach (string line in File.ReadAllLines(CacheFile, Encoding.UTF8))
                        {
                            int i = line.IndexOf('\t');
                            if (i <= 0) continue;
                            _cache[line.Substring(0, i)] = line.Substring(i + 1).Trim();
                        }
                    }
                }
                catch { }
                return _cache;
            }
        }

        public static string Cached(string nick)
        {
            if (string.IsNullOrEmpty(nick)) return "";
            string v;
            return Cache().TryGetValue(nick, out v) ? v : "";
        }

        private static void Save(string nick, string clan)
        {
            if (string.IsNullOrEmpty(nick) || string.IsNullOrEmpty(clan)) return;
            try
            {
                Cache()[nick] = clan;
                if (!string.IsNullOrEmpty(CacheFile))
                    File.AppendAllText(CacheFile, nick + "\t" + clan + "\r\n", new UTF8Encoding(false));
            }
            catch { }
        }

        public static string Fetch(string nick, out string message)
        {
            message = "";
            if (string.IsNullOrEmpty(nick)) return "";
            string cached = Cached(nick);
            if (!string.IsNullOrEmpty(cached)) return cached;
            try
            {
                string url = "https://wotgame.cn/zh-cn/community/accounts/#wot&at_search=" + Uri.EscapeDataString(nick);
                Program.RunLog("player clan fetch " + nick);
                string html = BanUpdater.FetchRenderedHtml(url, 12000);
                if (string.IsNullOrEmpty(html))
                {
                    message = "页面没有返回内容（可能被限流）";
                    return "";
                }
                string clan = ParseClan(html, nick);
                if (!string.IsNullOrEmpty(clan))
                {
                    Save(nick, clan);
                    return clan;
                }
                // 保存页面用于排查
                try
                {
                    string path = Path.Combine(Program.DataDir(), "player_page_" + Math.Abs(nick.GetHashCode()) + ".html");
                    File.WriteAllText(path, html.Length > 3 * 1024 * 1024 ? html.Substring(0, 3 * 1024 * 1024) : html, new UTF8Encoding(false));
                    message = "页面已保存：" + path;
                }
                catch { }
                return "";
            }
            catch (Exception ex)
            {
                message = "抓取失败：" + ex.Message;
                return "";
            }
        }

        private static string ParseClan(string html, string nick)
        {
            if (string.IsNullOrEmpty(html)) return "";
            // JSON 字段
            Match m = Regex.Match(html, @"""clan(?:_?abbrev|_?name|Abbrev|Name)?""\s*:\s*""([^""]{1,24})""", RegexOptions.IgnoreCase);
            if (m.Success && LooksLikeClan(m.Groups[1].Value)) return m.Groups[1].Value.Trim();
            // 页面文字：军团标签后面的名字
            m = Regex.Match(html, @"军团(?:</?[^>]*>|\s|：|:){1,12}([\u4e00-\u9fa5A-Za-z0-9_\-\u2605\u25a0\u25aa\u2022\u3000]{1,24})", RegexOptions.IgnoreCase);
            if (m.Success && LooksLikeClan(m.Groups[1].Value)) return m.Groups[1].Value.Trim();
            // 昵称附近的军团链接/标签
            m = Regex.Match(html, @"clan[^>]{0,80}>([^<]{1,24})<", RegexOptions.IgnoreCase);
            if (m.Success && LooksLikeClan(m.Groups[1].Value)) return m.Groups[1].Value.Trim();
            return "";
        }

        private static bool LooksLikeClan(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Trim();
            if (s.Length < 1 || s.Length > 24) return false;
            if (s == "—" || s == "-" || s == "无" || s == "无军团") return false;
            if (Regex.IsMatch(s, @"^[\d\s%\.\,]+$")) return false;
            return true;
        }
    }

    /// <summary>在程序内抓取官方军团成员：浏览器渲染官方军团搜索页/成员页并解析。</summary>
    public static class ClanService
    {
        public static List<ClanMember> FetchOfficialMembers(string clan, out string message)
        {
            message = "";
            List<ClanMember> result = new List<ClanMember>();
            if (string.IsNullOrEmpty(clan)) { message = "军团名为空"; return result; }
            string searchUrl = "https://wgn.wggames.cn/clans/wot/find_clan/?search=" + Uri.EscapeDataString(clan);
            Program.RunLog("clan fetch search " + clan);
            string searchHtml = BanUpdater.FetchRenderedHtml(searchUrl, 12000);
            SaveDump("clan_search", searchHtml);
            List<int> ids = FindClanIds(searchHtml);
            if (ids.Count == 0)
            {
                message = "没能在官方军团搜索页找到该军团（官方页面可能需要登录，或页面结构有变化）。已保存 clan_search.html 供分析。";
                return result;
            }
            string playersUrl = "https://wgn.wggames.cn/clans/wot/" + ids[0] + "/players/";
            Program.RunLog("clan fetch players url=" + playersUrl);
            string html = BanUpdater.FetchRenderedHtml(playersUrl, 18000);
            SaveDump("clan_players", html);
            result = ParseMembers(html);
            if (result.Count == 0) message = "已打开官方军团页，但没解析到成员（页面结构可能变化）。已保存 clan_players.html 供分析。";
            return result;
        }

        private static void SaveDump(string name, string html)
        {
            try
            {
                if (string.IsNullOrEmpty(html)) return;
                string path = Path.Combine(Program.DataDir(), name + ".html");
                string text = html.Length > 4 * 1024 * 1024 ? html.Substring(0, 4 * 1024 * 1024) : html;
                File.WriteAllText(path, text, new UTF8Encoding(false));
                Program.RunLog("clan dump " + path + " len=" + html.Length);
            }
            catch { }
        }

        private static List<int> FindClanIds(string html)
        {
            List<int> ids = new List<int>();
            if (string.IsNullOrEmpty(html)) return ids;
            foreach (Match m in Regex.Matches(html, @"/clans/wot/(\d+)/", RegexOptions.IgnoreCase))
            {
                int id;
                if (int.TryParse(m.Groups[1].Value, out id) && id > 0 && !ids.Contains(id)) ids.Add(id);
                if (ids.Count >= 8) break;
            }
            return ids;
        }

        private static bool IsRoleWord(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            string[] roles = new string[] { "指挥官", "副指挥官", "招募员", "初级军官", "军官", "士兵", "新兵", "预备役", "军团指挥官" };
            foreach (string r in roles) if (string.Equals(s, r, StringComparison.Ordinal)) return true;
            return false;
        }

        private static bool LooksLikeName(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Trim();
            if (s.Length < 1 || s.Length > 40) return false;
            if (Regex.IsMatch(s, @"^\d+$")) return false;
            if (IsRoleWord(s)) return false;
            string[] skip = new string[] { "昵称", "玩家", "玩家昵称", "职位", "角色", "场次", "胜率", "战斗力", "加入时间", "状态" };
            foreach (string w in skip) if (string.Equals(s, w, StringComparison.Ordinal)) return false;
            if (Regex.IsMatch(s, @"^[\d\s%\.\,\:\-\/]+$")) return false;
            return true;
        }

        private static List<ClanMember> ParseMembers(string html)
        {
            List<ClanMember> list = new List<ClanMember>();
            if (string.IsNullOrEmpty(html)) return list;
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (Match tr in Regex.Matches(html, @"<tr[^>]*>([\s\S]*?)</tr>", RegexOptions.IgnoreCase))
            {
                List<string> cells = new List<string>();
                foreach (Match td in Regex.Matches(tr.Groups[1].Value, @"<t[dh][^>]*>([\s\S]*?)</t[dh]>", RegexOptions.IgnoreCase))
                {
                    string c = Regex.Replace(td.Groups[1].Value, @"<[^>]*>", " ");
                    c = WebUtility.HtmlDecode(c);
                    c = Regex.Replace(c, @"\s+", " ").Trim();
                    cells.Add(c);
                }
                if (cells.Count < 2) continue;
                string name = null;
                string account = "";
                bool hasRole = false;
                foreach (string c in cells)
                {
                    if (IsRoleWord(c)) { hasRole = true; continue; }
                    if (Regex.IsMatch(c, @"^\d{6,12}$")) { if (account.Length == 0) account = c; continue; }
                    if (name == null && LooksLikeName(c)) name = c;
                }
                if (name != null && hasRole && seen.Add(name))
                {
                    ClanMember m = new ClanMember();
                    m.Name = name;
                    m.AccountId = account;
                    list.Add(m);
                }
            }

            // 兜底：按纯文本里的职位词前后行提取昵称
            if (list.Count == 0)
            {
                string text = Regex.Replace(html, @"<(script|style)[\s\S]*?</\1>", " ", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"<[^>]*>", "\n");
                text = WebUtility.HtmlDecode(text);
                string[] lines = text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 1; i < lines.Length; i++)
                {
                    string cur = lines[i].Trim();
                    if (!IsRoleWord(cur)) continue;
                    for (int k = 1; k <= 3 && i - k >= 0; k++)
                    {
                        string cand = lines[i - k].Trim();
                        if (LooksLikeName(cand) && seen.Add(cand))
                        {
                            ClanMember m = new ClanMember();
                            m.Name = cand;
                            list.Add(m);
                            break;
                        }
                    }
                }
            }
            return list;
        }
    }

    /// <summary>军团成员界面：展示本机回放里遇到过的该军团成员，并提供官方页面入口。</summary>
    public sealed class ClanForm : Form
    {
        private readonly string _clan;
        private ClanMemberList _listCtl;
        private Label _hint;
        private bool _officialFetching;

        public ClanForm(string clan, List<ClanMember> members)
        {
            _clan = string.IsNullOrEmpty(clan) ? "" : clan;
            SuspendLayout();
            Text = "军团成员";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.WindowBg;
            ClientSize = new Size(Theme.S(700), Theme.S(620));
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = Theme.Cached(9.5f);

            string name = string.IsNullOrEmpty(clan) ? "—" : clan;
            Label title = new Label();
            title.Text = "军团  " + name;
            title.Font = Theme.Cached(14f, FontStyle.Bold);
            title.ForeColor = Theme.TextPrimary;
            title.Location = new Point(Theme.S(20), Theme.S(16));
            title.Size = new Size(Theme.S(640), Theme.S(32));

            Label sub = new Label();
            sub.Text = "本机回放中遇到过 " + members.Count + " 名该军团成员 · 战斗力为本机场均本局战斗力";
            sub.Font = Theme.Cached(9f);
            sub.ForeColor = Theme.TextSecondary;
            sub.Location = new Point(Theme.S(22), Theme.S(50));
            sub.Size = new Size(Theme.S(660), Theme.S(22));

            ClanMemberList listCtl = new ClanMemberList();
            listCtl.Bounds = new Rectangle(Theme.S(20), Theme.S(84), Theme.S(660), Theme.S(430));
            _listCtl = listCtl;
            List<object> data = new List<object>();
            foreach (ClanMember m in members) data.Add(m);
            listCtl.SetRows(data);

            Label hint = new Label();
            _hint = hint;
            hint.Font = Theme.Cached(8.5f);
            hint.ForeColor = Theme.TextMuted;
            hint.Location = new Point(Theme.S(20), Theme.S(524));
            hint.Size = new Size(Theme.S(660), Theme.S(34));
            hint.Text = members.Count == 0
                ? "本机回放里还没遇到过该军团的玩家；可点「浏览器打开官方军团」在浏览器查看。"
                : "以上是本机回放中遇到过的该军团成员；完整成员名单请用「浏览器打开官方军团」查看。";

            int btnY = ClientSize.Height - Theme.S(48);
            FlatButton btnFetch = new FlatButton();
            btnFetch.Primary = true;
            btnFetch.Text = "抓取官方成员列表";
            btnFetch.Size = new Size(Theme.S(170), Theme.S(34));
            btnFetch.Location = new Point(Theme.S(20), btnY);
            btnFetch.Click += delegate { StartOfficialClanFetch(); };
            btnFetch.Visible = false;

            FlatButton btnOfficial = new FlatButton();
            btnOfficial.Text = "浏览器打开官方军团";
            btnOfficial.Size = new Size(Theme.S(170), Theme.S(34));
            btnOfficial.Location = new Point(Theme.S(20), btnY);
            btnOfficial.Click += delegate
            {
                try
                {
                    string url = "https://wgn.wggames.cn/clans/wot/find_clan/?search=" + Uri.EscapeDataString(name);
                    Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                }
                catch { }
            };

            FlatButton btnCopy = new FlatButton();
            btnCopy.Text = "复制军团名";
            btnCopy.Size = new Size(Theme.S(110), Theme.S(34));
            btnCopy.Location = new Point(Theme.S(200), btnY);
            btnCopy.Click += delegate
            {
                try { Clipboard.SetText(name); hint.Text = "已复制军团名：" + name; }
                catch { }
            };

            FlatButton btnClose = new FlatButton();
            btnClose.Text = "关闭";
            btnClose.Size = new Size(Theme.S(90), Theme.S(34));
            btnClose.Location = new Point(ClientSize.Width - Theme.S(20) - Theme.S(90), btnY);
            btnClose.Click += delegate { Close(); };

            Controls.Add(title);
            Controls.Add(sub);
            Controls.Add(listCtl);
            Controls.Add(hint);
            Controls.Add(btnFetch);
            Controls.Add(btnOfficial);
            Controls.Add(btnCopy);
            Controls.Add(btnClose);
            Shown += delegate { Native.DarkTitleBar(this); Program.EnableEscClose(this); };
            ResumeLayout(false);
        }

        private void StartOfficialClanFetch()
        {
            if (_officialFetching) return;
            _officialFetching = true;
            if (_hint != null) _hint.Text = "正在用浏览器渲染官方军团页并解析成员（首次约 10-25 秒，请稍候）…";
            string clan = _clan;
            Thread th = new Thread(delegate()
            {
                string msg;
                List<ClanMember> list = new List<ClanMember>();
                try { list = ClanService.FetchOfficialMembers(clan, out msg); }
                catch (Exception ex) { msg = "抓取失败：" + ex.Message; }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _officialFetching = false;
                        if (IsDisposed) return;
                        if (list.Count > 0)
                        {
                            List<object> data = new List<object>();
                            foreach (ClanMember m in list) data.Add(m);
                            if (_listCtl != null) _listCtl.SetRows(data);
                            if (_hint != null) _hint.Text = "已加载官方军团成员 " + list.Count + " 人（来自官方页面，昵称/账号ID 由页面解析）。";
                        }
                        else if (_hint != null)
                        {
                            _hint.Text = msg;
                        }
                    });
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }
    }

    /// <summary>封禁名单统计页：汇总本机回放里遇到过的封禁玩家。</summary>
    public sealed class BanStatsForm : Form
    {
        private readonly List<BattleRecord> _all;
        private readonly List<BanStatRow> _rows = new List<BanStatRow>();
        private readonly StatCard[] _cards = new StatCard[6];
        private BanStatsList _list;
        private SearchBox _search;
        private Label _source;
        private Label _title;
        private readonly Action _onCheckBans;
        private readonly Action _onImportBans;
        private readonly Action _onOpenList;
        private FlatButton _btnCheck;
        private FlatButton _btnImport;
        private FlatButton _btnOpen;
        private FlatButton _btnCopy;
        private FlatButton _btnExport;
        private readonly List<BattleRecord> _maxBannedBattles = new List<BattleRecord>();
        private readonly HashSet<int> _banYears = new HashSet<int>();
        private Label _yearLabel;
        private readonly List<FlatButton> _yearButtons = new List<FlatButton>();
        private int _dateFilter;
        private Label _dateLabel;
        private readonly List<FlatButton> _dateButtons = new List<FlatButton>();
        private Label _rangeInfo;
        private int _reasonFilter;
        private int _durationFilter;
        private Label _reasonLabel;
        private Label _durationLabel;
        private readonly List<FlatButton> _reasonButtons = new List<FlatButton>();
        private readonly List<FlatButton> _durationButtons = new List<FlatButton>();
        private int _maxBannedCount;
        private readonly BanDatabase _bans;
        private SearchBox _banSearch;
        private FlatButton _btnBanSearch;
        private Label _banSearchLabel;

        public BanStatsForm(List<BattleRecord> all, Action onCheckBans = null, Action onImportBans = null, Action onOpenList = null, BanDatabase bans = null)
        {
            _all = all == null ? new List<BattleRecord>() : all;
            _onCheckBans = onCheckBans;
            _onImportBans = onImportBans;
            _onOpenList = onOpenList;
            _bans = bans;
            SuspendLayout();
            Text = "封禁名单";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.WindowBg;
            ClientSize = new Size(Theme.S(1200), Theme.S(780));
            MinimumSize = new Size(Theme.S(1000), Theme.S(650));
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = Theme.Cached(9.5f);

            _title = new Label();
            _title.Text = "封禁名单统计";
            _title.Font = Theme.Cached(15f, FontStyle.Bold);
            _title.ForeColor = Theme.TextPrimary;
            _title.AutoSize = false;

            string[] titles = new string[] { "遭遇过封禁玩家的场次", "占你总场次", "封禁玩家在敌方对局数", "封禁玩家在己方对局数", "敌我双方都有封禁", "单场最多封禁玩家（点开）" };
            for (int i = 0; i < _cards.Length; i++)
            {
                _cards[i] = new StatCard();
                _cards[i].Title = titles[i];
                if (i == 1) _cards[i].ValueColor = Theme.Friendly;
                if (i == 5)
                {
                    _cards[i].Clickable = true;
                    _cards[i].Clicked += delegate { ShowMaxBannedBattles(); };
                }
                Controls.Add(_cards[i]);
            }

            _source = new Label();
            _source.AutoSize = false;
            _source.Font = Theme.Cached(9f);
            _source.ForeColor = Theme.TextSecondary;

            _search = new SearchBox();
            _search.Placeholder = "搜索玩家名 / 军团";
            _search.ValueChanged += delegate { ApplyFilter(); };

            _list = new BanStatsList();
            _list.PlayerClicked += delegate(BanStatRow r)
            {
                if (r == null) return;
                using (BanBattlesForm dlg = new BanBattlesForm(r))
                {
                    dlg.ShowDialog(this);
                }
            };

            _yearLabel = new Label();
            _yearLabel.Text = "封禁年份：";
            _yearLabel.AutoSize = false;
            _yearLabel.Font = Theme.Cached(9f);
            _yearLabel.ForeColor = Theme.TextSecondary;
            Controls.Add(_yearLabel);
            int[] yearChoices = new int[] { 0, 2020, 2021, 2022, 2023, 2024, 2025, 2026 };
            for (int yi = 0; yi < yearChoices.Length; yi++)
            {
                int yy = yearChoices[yi];
                FlatButton yb = new FlatButton();
                yb.Text = yy == 0 ? "全部" : yy.ToString();
                yb.Font = Theme.Cached(8.5f);
                yb.Primary = yy == 0;
                yb.Click += delegate
                {
                    if (yy == 0) _banYears.Clear();
                    else if (_banYears.Contains(yy)) _banYears.Remove(yy);
                    else _banYears.Add(yy);
                    UpdateYearButtons();
                    Compute();
                    ApplyFilter();
                };
                Controls.Add(yb);
                _yearButtons.Add(yb);
            }
            _dateLabel = new Label();
            _dateLabel.Text = "时间范围：";
            _dateLabel.AutoSize = false;
            _dateLabel.Font = Theme.Cached(9f);
            _dateLabel.ForeColor = Theme.TextSecondary;
            Controls.Add(_dateLabel);
            string[] dateTexts = new string[] { "全部", "今日", "7天" };
            for (int dti = 0; dti < dateTexts.Length; dti++)
            {
                int dv = dti;
                FlatButton dbtn = new FlatButton();
                dbtn.Text = dateTexts[dti];
                dbtn.Font = Theme.Cached(8.5f);
                dbtn.Primary = dv == 0;
                dbtn.Click += delegate
                {
                    _dateFilter = dv;
                    UpdateDateButtons();
                    Compute();
                    ApplyFilter();
                };
                Controls.Add(dbtn);
                _dateButtons.Add(dbtn);
            }
            _rangeInfo = new Label();
            _rangeInfo.AutoSize = false;
            _rangeInfo.Font = Theme.Cached(8.5f);
            _rangeInfo.ForeColor = Theme.TextMuted;
            Controls.Add(_rangeInfo);

            _reasonLabel = new Label();
            _reasonLabel.Text = "封禁原因：";
            _reasonLabel.AutoSize = false;
            _reasonLabel.Font = Theme.Cached(9f);
            _reasonLabel.ForeColor = Theme.TextSecondary;
            Controls.Add(_reasonLabel);
            string[] reasonTexts = new string[] { "全部", "脚本", "插件" };
            for (int ri = 0; ri < reasonTexts.Length; ri++)
            {
                int rv = ri;
                FlatButton rb = new FlatButton();
                rb.Text = reasonTexts[ri];
                rb.Font = Theme.Cached(8.5f);
                rb.Primary = rv == 0;
                rb.Click += delegate
                {
                    _reasonFilter = rv;
                    UpdateFilterButtons();
                    Compute();
                    ApplyFilter();
                };
                Controls.Add(rb);
                _reasonButtons.Add(rb);
            }

            _durationLabel = new Label();
            _durationLabel.Text = "封禁时长：";
            _durationLabel.AutoSize = false;
            _durationLabel.Font = Theme.Cached(9f);
            _durationLabel.ForeColor = Theme.TextSecondary;
            Controls.Add(_durationLabel);
            string[] durationTexts = new string[] { "全部", "7天", "永久" };
            for (int di = 0; di < durationTexts.Length; di++)
            {
                int dv = di;
                FlatButton db = new FlatButton();
                db.Text = durationTexts[di];
                db.Font = Theme.Cached(8.5f);
                db.Primary = dv == 0;
                db.Click += delegate
                {
                    _durationFilter = dv;
                    UpdateFilterButtons();
                    Compute();
                    ApplyFilter();
                };
                Controls.Add(db);
                _durationButtons.Add(db);
            }
            Compute();
            try
{
                string ys = Environment.GetEnvironmentVariable("WOTBM_BANSTATS_YEAR");
                if (!string.IsNullOrEmpty(ys))
                {
                    _banYears.Clear();
                    foreach (string one in ys.Split(','))
                    {
                        int oy;
                        if (int.TryParse(one.Trim(), out oy) && oy >= 2020 && oy <= 2026) _banYears.Add(oy);
                    }
                    UpdateYearButtons();
                }
                string rs = Environment.GetEnvironmentVariable("WOTBM_BANSTATS_REASON");
                int rfv;
                if (!string.IsNullOrEmpty(rs) && int.TryParse(rs, out rfv) && rfv > 0) _reasonFilter = rfv;
                string ds = Environment.GetEnvironmentVariable("WOTBM_BANSTATS_DURATION");
                int dfv;
                if (!string.IsNullOrEmpty(ds) && int.TryParse(ds, out dfv) && dfv > 0) _durationFilter = dfv;
                UpdateFilterButtons();
                Compute();
                {
                }
            }
            catch { }
            _btnCheck = new FlatButton();
            _btnCheck.Text = "检查封禁名单更新";
            _btnCheck.Size = new Size(Theme.S(150), Theme.S(30));
            _btnCheck.Click += delegate { if (_onCheckBans != null) _onCheckBans(); };
            _btnImport = new FlatButton();
            _btnImport.Text = "导入封号名单";
            _btnImport.Size = new Size(Theme.S(120), Theme.S(30));
            _btnImport.Click += delegate { if (_onImportBans != null) _onImportBans(); };
            _btnOpen = new FlatButton();
            _btnOpen.Text = "打开官网公示";
            _btnOpen.Size = new Size(Theme.S(120), Theme.S(30));
            _btnOpen.Click += delegate { if (_onOpenList != null) _onOpenList(); };
            _banSearchLabel = new Label();
            _banSearchLabel.Text = "封禁玩家搜索：";
            _banSearchLabel.AutoSize = false;
            _banSearchLabel.Font = Theme.Cached(9f);
            _banSearchLabel.ForeColor = Theme.TextSecondary;
            _banSearch = new SearchBox();
            _banSearch.Placeholder = "封禁玩家搜索（昵称 / 账号ID）";
            _banSearch.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; OpenBanSearch(); }
            };
            _btnBanSearch = new FlatButton();
            _btnBanSearch.Text = "搜索";
            _btnBanSearch.ShowBorder = true;
            _btnBanSearch.Click += delegate { OpenBanSearch(); };
            _btnCopy = new FlatButton();
            _btnCopy.Text = "复制封号名单";
            _btnCopy.Size = new Size(Theme.S(120), Theme.S(30));
            _btnCopy.Click += delegate { CopyStatsRows(); };
            _btnExport = new FlatButton();
            _btnExport.Text = "导出 CSV";
            _btnExport.Size = new Size(Theme.S(90), Theme.S(30));
            _btnExport.Click += delegate { ExportStatsCsv(); };
            Controls.Add(_btnCheck);
            Controls.Add(_btnImport);
            Controls.Add(_btnOpen);
            Controls.Add(_btnCopy);
            Controls.Add(_btnExport);
            Controls.Add(_banSearchLabel);
            Controls.Add(_banSearch);
            Controls.Add(_btnBanSearch);
            Controls.Add(_title);
            Controls.Add(_source);
            Controls.Add(_search);
            Controls.Add(_list);

            Resize += delegate { LayoutUi(); };
            LayoutUi();
            Shown += delegate
            {
                Native.DarkTitleBar(this);
                Program.EnableEscClose(this);
                ApplyFilter();
            };
            ResumeLayout(false);
        }

        private void Compute()
        {
            _rows.Clear();
            _maxBannedBattles.Clear();
            int total = _all.Count;
            DateTime rangeToday = DateTime.Today;
            int rangeTotal = 0;
            foreach (BattleRecord rb in _all)
            {
                if (rb != null && InDateRange(rb)) rangeTotal++;
            }
            int hit = 0, enemyHit = 0, allyHit = 0, bothHit = 0, maxBanned = 0;
            Dictionary<string, BanStatRow> map = new Dictionary<string, BanStatRow>(StringComparer.OrdinalIgnoreCase);
            foreach (BattleRecord b in _all)
            {
                if (b == null || b.Players == null) continue;
                if (!InDateRange(b)) continue;
                int myTeam = b.RecorderTeam > 0 ? b.RecorderTeam : 1;
                bool any = false, enemy = false, ally = false;
                int banned = 0;
                foreach (PlayerEntry p in b.Players)
                {
                    if (p == null || !p.Banned || string.IsNullOrEmpty(p.Name)) continue;
                    if (_banYears.Count > 0 && !_banYears.Contains(BanYear(p.Ban))) continue;
                    if (!ReasonMatches(p.Ban)) continue;
                    if (!DurationMatches(p.Ban)) continue;
                    any = true;
                    banned++;
                    bool isEnemy = p.Team > 0 && p.Team != myTeam;
                    if (isEnemy) enemy = true; else ally = true;
                    BanStatRow row;
                    if (!map.TryGetValue(p.Name, out row))
                    {
                        row = new BanStatRow();
                        row.Name = p.Name;
                        map[p.Name] = row;
                    }
                    if (string.IsNullOrEmpty(row.Clan)) row.Clan = p.Clan == null ? "" : p.Clan;
                    if (string.IsNullOrEmpty(row.AccountId)) row.AccountId = p.AccountId == null ? "" : p.AccountId;
                    if (row.Ban == null) row.Ban = p.Ban;
                    row.Total++;
                    if (isEnemy) row.Enemy++; else row.Ally++;
                    row.Battles.Add(b);
                    DateTime t = b.Time;
                    if (t != DateTime.MinValue)
                    {
                        if (row.FirstTime == DateTime.MinValue || t < row.FirstTime) row.FirstTime = t;
                        if (row.LastTime == DateTime.MinValue || t > row.LastTime) row.LastTime = t;
                    }
                }
                if (any)
                {
                    hit++;
                    if (banned > maxBanned)
                    {
                        maxBanned = banned;
                        _maxBannedBattles.Clear();
                        _maxBannedBattles.Add(b);
                    }
                    else if (banned == maxBanned && banned > 0)
                    {
                        _maxBannedBattles.Add(b);
                    }
                }
                if (enemy) enemyHit++;
                if (ally) allyHit++;
                if (enemy && ally) bothHit++;
            }
            _maxBannedCount = maxBanned;
            _rows.AddRange(map.Values);
            // 默认按“最近同场”从最新到最旧排序（无同场记录的排最后；同日期按同场次数、昵称）
            _rows.Sort(delegate(BanStatRow a, BanStatRow c)
            {
                int byTime = c.LastTime.CompareTo(a.LastTime);
                if (byTime != 0) return byTime;
                if (a.Total != c.Total) return c.Total - a.Total;
                return string.Compare(a.Name, c.Name, StringComparison.OrdinalIgnoreCase);
            });

            _cards[0].Value = hit.ToString("N0");
            _cards[1].Value = rangeTotal > 0 ? (hit * 100.0 / rangeTotal).ToString("0.0") + "%" : "—";
            _cards[2].Value = enemyHit.ToString("N0");
            _cards[3].Value = allyHit.ToString("N0");
            _cards[4].Value = bothHit.ToString("N0");
            _cards[5].Value = maxBanned.ToString("N0") + " 个";
            string timeName = _dateFilter == 1 ? "今日" : (_dateFilter == 2 ? "近 7 天" : "全部");
            _rangeInfo.Text = "时间范围：" + timeName + " · 共 " + rangeTotal + " 场，其中 " + hit + " 场遇到封禁玩家（" + (rangeTotal > 0 ? (hit * 100.0 / rangeTotal).ToString("0.0") + "%" : "—") + "）";
            string yearText = "";
            if (_banYears.Count > 0)
            {
                List<int> ylist = new List<int>(_banYears);
                ylist.Sort();
                string ytxt = "";
                for (int yi2 = 0; yi2 < ylist.Count; yi2++)
                {
                    if (yi2 > 0) ytxt += "、";
                    ytxt += ylist[yi2];
                }
                yearText = "，封禁年份 " + ytxt;
            }
            if (_reasonFilter != 0) yearText += "，" + (_reasonFilter == 1 ? "脚本" : "插件") + "封禁";
            if (_durationFilter != 0) yearText += "，" + (_durationFilter == 1 ? "7天" : "永久");
            _source.Text = "遭遇过的已封禁玩家（来源：本机回放 + 内置封号库，共 " + _rows.Count + " 名" + yearText + " · 点击名字查看同场记录）";
        }

        private void LayoutUi()
        {
            int pad = Theme.S(18);
            int W = ClientSize.Width;
            int H = ClientSize.Height;
            _title.Bounds = new Rectangle(pad, Theme.S(14), Theme.S(360), Theme.S(30));
            int bRight = W - pad;
            if (_btnExport != null) { _btnExport.Bounds = new Rectangle(bRight - Theme.S(90), Theme.S(12), Theme.S(90), Theme.S(30)); bRight -= Theme.S(96); }
            if (_btnCopy != null) { _btnCopy.Bounds = new Rectangle(bRight - Theme.S(120), Theme.S(12), Theme.S(120), Theme.S(30)); bRight -= Theme.S(126); }
            if (_btnOpen != null) { _btnOpen.Bounds = new Rectangle(bRight - Theme.S(110), Theme.S(12), Theme.S(110), Theme.S(30)); bRight -= Theme.S(116); }
            if (_btnImport != null) { _btnImport.Bounds = new Rectangle(bRight - Theme.S(110), Theme.S(12), Theme.S(110), Theme.S(30)); bRight -= Theme.S(116); }
            if (_btnCheck != null) { _btnCheck.Bounds = new Rectangle(bRight - Theme.S(140), Theme.S(12), Theme.S(140), Theme.S(30)); }
            int gap = Theme.S(10);
            int cardW = Math.Max(Theme.S(120), (W - pad * 2 - gap * 5) / 6);
            _banSearchLabel.Bounds = new Rectangle(pad, Theme.S(58), Theme.S(108), Theme.S(22));
            _banSearch.Bounds = new Rectangle(pad + Theme.S(112), Theme.S(52), Theme.S(268), Theme.S(34));
            _btnBanSearch.Bounds = new Rectangle(pad + Theme.S(390), Theme.S(55), Theme.S(90), Theme.S(30));
            int cardY = Theme.S(100);
            int cardH = Theme.S(84);
            for (int i = 0; i < _cards.Length; i++)
                _cards[i].Bounds = new Rectangle(pad + i * (cardW + gap), cardY, cardW, cardH);
            int sourceY = cardY + cardH + Theme.S(14);
            _source.Bounds = new Rectangle(pad, sourceY, W - pad * 2, Theme.S(22));
            int searchY = sourceY + Theme.S(28);
            _search.Bounds = new Rectangle(pad, searchY, Theme.S(330), Theme.S(34));
            int yearX = _search.Bounds.Right + Theme.S(14);
            _yearLabel.Bounds = new Rectangle(yearX, searchY + Theme.S(6), Theme.S(74), Theme.S(22));
            int btnX = _yearLabel.Bounds.Right + Theme.S(4);
            for (int i = 0; i < _yearButtons.Count; i++)
            {
                _yearButtons[i].Bounds = new Rectangle(btnX + i * (Theme.S(58) + Theme.S(6)), searchY + Theme.S(3), Theme.S(58), Theme.S(30));
            }
            int filter2Y = searchY + Theme.S(40);
            _reasonLabel.Bounds = new Rectangle(pad, filter2Y + Theme.S(6), Theme.S(76), Theme.S(22));
            int rbtnX = _reasonLabel.Bounds.Right + Theme.S(2);
            for (int i = 0; i < _reasonButtons.Count; i++)
            {
                _reasonButtons[i].Bounds = new Rectangle(rbtnX + i * (Theme.S(64) + Theme.S(6)), filter2Y + Theme.S(3), Theme.S(64), Theme.S(30));
            }
            int durLabelX = rbtnX + _reasonButtons.Count * (Theme.S(64) + Theme.S(6)) + Theme.S(22);
            _durationLabel.Bounds = new Rectangle(durLabelX, filter2Y + Theme.S(6), Theme.S(76), Theme.S(22));
            int dbtnX = _durationLabel.Bounds.Right + Theme.S(2);
            for (int i = 0; i < _durationButtons.Count; i++)
            {
                _durationButtons[i].Bounds = new Rectangle(dbtnX + i * (Theme.S(64) + Theme.S(6)), filter2Y + Theme.S(3), Theme.S(64), Theme.S(30));
            }
            int filter3Y = filter2Y + Theme.S(40);
            _dateLabel.Bounds = new Rectangle(pad, filter3Y + Theme.S(6), Theme.S(76), Theme.S(22));
            int dateBtnX = _dateLabel.Bounds.Right + Theme.S(2);
            for (int i = 0; i < _dateButtons.Count; i++)
            {
                _dateButtons[i].Bounds = new Rectangle(dateBtnX + i * (Theme.S(64) + Theme.S(6)), filter3Y + Theme.S(3), Theme.S(64), Theme.S(30));
            }
            _rangeInfo.Bounds = new Rectangle(dateBtnX + _dateButtons.Count * (Theme.S(64) + Theme.S(6)) + Theme.S(18), filter3Y + Theme.S(7), W - pad - (dateBtnX + _dateButtons.Count * (Theme.S(64) + Theme.S(6)) + Theme.S(18)), Theme.S(22));
            int listY = searchY + Theme.S(122);
            _list.Bounds = new Rectangle(pad, listY, W - pad * 2, Math.Max(Theme.S(160), H - listY - pad));
            _list.Invalidate();
            _list.Invalidate();
        }

        private void UpdateDateButtons()
        {
            for (int i = 0; i < _dateButtons.Count; i++)
            {
                _dateButtons[i].Primary = (i == _dateFilter);
                _dateButtons[i].Invalidate();
            }
        }

        private bool InDateRange(BattleRecord b)
        {
            if (_dateFilter == 0 || b == null) return true;
            DateTime today = DateTime.Today;
            if (_dateFilter == 1) return b.Time.Date == today;
            return b.Time.Date >= today.AddDays(-6);
        }


        private void UpdateYearButtons()
        {
            for (int i = 0; i < _yearButtons.Count; i++)
            {
                int year = i == 0 ? 0 : 2019 + i;
                _yearButtons[i].Primary = i == 0 ? (_banYears.Count == 0) : _banYears.Contains(year);
                _yearButtons[i].Invalidate();
            }
        }

        private void UpdateFilterButtons()
        {
            for (int i = 0; i < _reasonButtons.Count; i++)
            {
                _reasonButtons[i].Primary = (i == _reasonFilter);
                _reasonButtons[i].Invalidate();
            }
            for (int i = 0; i < _durationButtons.Count; i++)
            {
                _durationButtons[i].Primary = (i == _durationFilter);
                _durationButtons[i].Invalidate();
            }
        }

        private bool ReasonMatches(BanInfo b)
        {
            if (_reasonFilter == 0) return true;
            string r = b == null || b.Reason == null ? "" : b.Reason;
            if (_reasonFilter == 1) return r.IndexOf("脚本", StringComparison.Ordinal) >= 0;
            return r.IndexOf("插件", StringComparison.Ordinal) >= 0;
        }

        private bool DurationMatches(BanInfo b)
        {
            if (_durationFilter == 0) return true;
            string d = b == null || b.Duration == null ? "" : b.Duration;
            if (_durationFilter == 1) return d.IndexOf("天", StringComparison.Ordinal) >= 0;
            return d.IndexOf("永久", StringComparison.Ordinal) >= 0 || d.IndexOf("永封", StringComparison.Ordinal) >= 0;
        }
        private static int BanYear(BanInfo b)
        {
            if (b == null || string.IsNullOrEmpty(b.Day) || b.Day.Length < 4) return 0;
            int y;
            return int.TryParse(b.Day.Substring(0, 4), out y) ? y : 0;
        }
        private void ShowMaxBannedBattles()
        {
            using (MaxBannedForm dlg = new MaxBannedForm(_maxBannedBattles, _maxBannedCount))
            {
                dlg.ShowDialog(this);
            }
        }
        private List<BanStatRow> FilteredStatsRows()
        {
            string q = _search.Text == null ? "" : _search.Text.Trim();
            List<BanStatRow> rows = new List<BanStatRow>();
            foreach (BanStatRow r in _rows)
            {
                if (q.Length > 0 && r.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0
                    && (r.Clan == null || r.Clan.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)) continue;
                rows.Add(r);
            }
            return rows;
        }

        private void CopyStatsRows()
        {
            List<BanStatRow> rows = FilteredStatsRows();
            StringBuilder sb = new StringBuilder();
            foreach (BanStatRow r in rows) sb.AppendLine(r.Name);
            try
            {
                Clipboard.SetText(sb.ToString());
                _source.Text = "已复制当前筛选的封号名单：" + rows.Count + " 名";
            }
            catch { }
        }

        private static string CsvCell(string s)
        {
            if (s == null) return "";
            if (s.IndexOf(',') >= 0 || s.IndexOf('"') >= 0 || s.IndexOf('\n') >= 0 || s.IndexOf('\r') >= 0)
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        private void ExportStatsCsv()
        {
            List<BanStatRow> rows = FilteredStatsRows();
            SaveFileDialog dlg = new SaveFileDialog();
            dlg.Title = "导出封禁名单统计";
            dlg.Filter = "CSV 文件 (*.csv)|*.csv|所有文件 (*.*)|*.*";
            dlg.FileName = "封禁名单统计_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".csv";
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("玩家,军团,账号ID,同场次数,敌方,队友,首次同场,最近同场,封禁日期,封禁原因");
            foreach (BanStatRow r in rows)
            {
                sb.Append(CsvCell(r.Name)).Append(',')
                  .Append(CsvCell(r.Clan)).Append(',')
                  .Append(CsvCell(r.AccountId)).Append(',')
                  .Append(r.Total).Append(',')
                  .Append(r.Enemy).Append(',')
                  .Append(r.Ally).Append(',')
                  .Append(CsvCell(r.FirstText)).Append(',')
                  .Append(CsvCell(r.LastText)).Append(',')
                  .Append(CsvCell(r.BanDayText)).Append(',')
                  .Append(CsvCell(r.BanReasonText)).AppendLine();
            }
            try
            {
                File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
                _source.Text = "已导出封禁名单统计：" + rows.Count + " 行";
            }
            catch (Exception ex) { DarkMessageBox.Show(this, "导出失败：" + ex.Message, "导出 CSV"); }
        }
        private static bool IsDigits(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++) if (s[i] < '0' || s[i] > '9') return false;
            return true;
        }

        private BanStatRow FindBanStatRow(string q, bool numeric)
        {
            foreach (BanStatRow r in _rows)
            {
                if (numeric && string.Equals(r.AccountId, q, StringComparison.Ordinal)) return r;
                if (!numeric && string.Equals(r.Name, q, StringComparison.OrdinalIgnoreCase)) return r;
            }
            return null;
        }

        private void OpenBanSearch()
        {
            string q = _banSearch == null || _banSearch.Text == null ? "" : _banSearch.Text.Trim();
            if (q.Length == 0) return;
            bool numeric = IsDigits(q) && q.Length >= 5;
            bool byAccountId = false;
            BanInfo info = _bans == null ? null : _bans.Find(q, out byAccountId);
            BanStatRow row = FindBanStatRow(q, numeric);
            using (BanPlayerSearchForm dlg = new BanPlayerSearchForm(q, numeric, info, byAccountId, row))
            {
                dlg.ShowDialog(this);
            }
        }
        private void ApplyFilter()
        {
            string q = _search.Text == null ? "" : _search.Text.Trim();
            List<object> data = new List<object>();
            foreach (BanStatRow r in _rows)
            {
                if (q.Length > 0)
                {
                    if (r.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0
                        && (r.Clan == null || r.Clan.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)) continue;
                }
                data.Add(r);
            }
            _list.SetRows(data);
            _source.Text = "遭遇过的已封禁玩家（来源：本机回放 + 内置封号库，共 " + _rows.Count + " 名"
                + (q.Length > 0 ? "，筛选出 " + data.Count + " 名" : "") + " · 点击名字查看同场记录）";
        }
    }

    /// <summary>单场封禁玩家最多的场次列表。</summary>
    public sealed class MaxBannedForm : Form
    {
        private readonly List<BattleRecord> _battles;
        private BattleList _list;
        private BattlePlayersList _detailAlly;
        private BattlePlayersList _detailEnemy;
        private Label _detailHeader;
        private Label _hint;
        private Label _allyHeader;
        private Label _enemyHeader;

        public MaxBannedForm(List<BattleRecord> battles, int maxCount)
        {
            _battles = battles == null ? new List<BattleRecord>() : battles;
            SuspendLayout();
            Text = "单场最多封禁玩家的场次";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.WindowBg;
            ClientSize = new Size(Theme.S(1250), Theme.S(720));
            MinimumSize = new Size(Theme.S(1050), Theme.S(620));
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = Theme.Cached(9.5f);

            Label title = new Label();
            title.Text = "单场最多封禁玩家：" + maxCount + " 个（共 " + _battles.Count + " 场）";
            title.Font = Theme.Cached(14f, FontStyle.Bold);
            title.ForeColor = Theme.TextPrimary;
            title.AutoSize = false;

            _list = new BattleList();
            _list.AutoSelectFirst = true;
            List<object> data = new List<object>();
            foreach (BattleRecord b in _battles) data.Add(b);
            _list.SetRows(data);
            _list.SelectionChanged += delegate { RefreshDetail(); };

            _detailHeader = new Label();
            _detailHeader.AutoSize = false;
            _detailHeader.Font = Theme.Cached(9.5f);
            _detailHeader.ForeColor = Theme.TextPrimary;

            _detailAlly = new BattlePlayersList();
            _detailEnemy = new BattlePlayersList();

            _allyHeader = new Label();
            _allyHeader.AutoSize = false;
            _allyHeader.Font = Theme.Cached(9.5f, FontStyle.Bold);
            _allyHeader.ForeColor = Theme.Friendly;

            _enemyHeader = new Label();
            _enemyHeader.AutoSize = false;
            _enemyHeader.Font = Theme.Cached(9.5f, FontStyle.Bold);
            _enemyHeader.ForeColor = Theme.DangerText;

            _hint = new Label();
            _hint.Text = "上方选择场次，下方显示该场全部玩家的本场数据；红色昵称/封号为封禁玩家，其余为同场正常玩家。";
            _hint.Font = Theme.Cached(8.5f);
            _hint.ForeColor = Theme.TextMuted;
            _hint.AutoSize = false;


            FlatButton btnClose = new FlatButton();
            btnClose.Primary = true;
            btnClose.Text = "关闭";
            btnClose.Size = new Size(Theme.S(90), Theme.S(34));
            btnClose.Click += delegate { Close(); };

            Controls.Add(title);
            Controls.Add(_list);
            Controls.Add(_detailHeader);
            Controls.Add(_allyHeader);
            Controls.Add(_detailAlly);
            Controls.Add(_enemyHeader);
            Controls.Add(_detailEnemy);
            Controls.Add(_hint);
            Controls.Add(btnClose);
            Resize += delegate { LayoutUi(btnClose, title); };
            LayoutUi(btnClose, title);
            Shown += delegate
            {
                Native.DarkTitleBar(this);
                Program.EnableEscClose(this);
                RefreshDetail();
            };
            ResumeLayout(false);
        }

        private void LayoutUi(FlatButton btnClose, Label title)
        {
            int pad = Theme.S(20);
            int W = ClientSize.Width;
            int H = ClientSize.Height;
            title.Bounds = new Rectangle(pad, Theme.S(14), W - pad * 2, Theme.S(30));
            int topH = Theme.S(140);
            _list.Bounds = new Rectangle(pad, Theme.S(52), W - pad * 2, topH);
            _detailHeader.Bounds = new Rectangle(pad, Theme.S(52) + topH + Theme.S(12), W - pad * 2, Theme.S(24));
            int headersY = _detailHeader.Bounds.Bottom + Theme.S(6);
            int colGap = Theme.S(14);
            int colW = (W - pad * 2 - colGap) / 2;
            _allyHeader.Bounds = new Rectangle(pad, headersY, colW, Theme.S(22));
            _enemyHeader.Bounds = new Rectangle(pad + colW + colGap, headersY, colW, Theme.S(22));
            int listsY = headersY + Theme.S(24);
            int btnH = Theme.S(34);
            btnClose.Location = new Point(W - pad - btnClose.Width, H - pad - btnH);
            int hintY = btnClose.Top - Theme.S(28);
            int listH = Math.Max(Theme.S(100), hintY - Theme.S(8) - listsY);
            _detailAlly.Bounds = new Rectangle(pad, listsY, colW, listH);
            _detailEnemy.Bounds = new Rectangle(pad + colW + colGap, listsY, colW, listH);
            _hint.Bounds = new Rectangle(pad, hintY, W - pad - btnClose.Width - Theme.S(20), Theme.S(20));
        }
        private void RefreshDetail()
        {
            if (_list == null || _detailAlly == null || _detailEnemy == null) return;
            int idx = _list.SelectedIndex;
            if (idx < 0 || idx >= _battles.Count)
            {
                _detailAlly.SetRows(new List<object>());
                _detailEnemy.SetRows(new List<object>());
                if (_detailHeader != null) _detailHeader.Text = "请选择上方场次";
                return;
            }
            BattleRecord b = _battles[idx];
            int myTeam = b.RecorderTeam > 0 ? b.RecorderTeam : 1;
            List<BannedBattlePlayerRow> allyRows = new List<BannedBattlePlayerRow>();
            List<BannedBattlePlayerRow> enemyRows = new List<BannedBattlePlayerRow>();
            int allyBanned = 0, enemyBanned = 0;
            foreach (PlayerEntry p in b.Players)
            {
                if (p == null) continue;
                bool isEnemy = p.Team > 0 && p.Team != myTeam;
                BannedBattlePlayerRow r = new BannedBattlePlayerRow();
                r.Player = p;
                r.IsEnemy = isEnemy;
                if (isEnemy) { enemyRows.Add(r); if (p.Banned) enemyBanned++; }
                else { allyRows.Add(r); if (p.Banned) allyBanned++; }
            }
            Comparison<BannedBattlePlayerRow> sort = delegate(BannedBattlePlayerRow a, BannedBattlePlayerRow c)
            {
                int da = a.Player.Stats == null ? 0 : a.Player.Stats.DamageDealt;
                int dc = c.Player.Stats == null ? 0 : c.Player.Stats.DamageDealt;
                if (da != dc) return dc - da;
                return string.Compare(a.Player.Name, c.Player.Name, StringComparison.OrdinalIgnoreCase);
            };
            allyRows.Sort(sort);
            enemyRows.Sort(sort);
            List<object> allyData = new List<object>();
            foreach (BannedBattlePlayerRow r in allyRows) allyData.Add(r);
            List<object> enemyData = new List<object>();
            foreach (BannedBattlePlayerRow r in enemyRows) enemyData.Add(r);
            _detailAlly.SetRows(allyData);
            _detailEnemy.SetRows(enemyData);
            _allyHeader.Text = "我方（" + allyRows.Count + " 人 · 封禁 " + allyBanned + "）";
            _enemyHeader.Text = "敌方（" + enemyRows.Count + " 人 · 封禁 " + enemyBanned + "）";
            string mode = string.IsNullOrEmpty(b.Mode) ? "" : " · " + b.Mode;
            _detailHeader.Text = "选中场次：" + b.FullTimeText + " · " + b.MapDisplay + mode + " · 结果：" + b.Result
                + " · 用时 " + b.DurationText + " · 录制者：" + b.RecorderName
                + " · 封禁玩家 " + (allyBanned + enemyBanned) + " / " + b.Players.Count + " 人";
        }
    }

    /// <summary>某个封禁玩家的同场记录。</summary>
    public sealed class BanBattlesForm : Form
    {
        public BanBattlesForm(BanStatRow row)
        {
            SuspendLayout();
            Text = "同场记录";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.WindowBg;
            ClientSize = new Size(Theme.S(780), Theme.S(600));
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = Theme.Cached(9.5f);

            Label title = new Label();
            title.Text = row == null ? "" : row.Name;
            title.Font = Theme.Cached(14f, FontStyle.Bold);
            title.ForeColor = Theme.TextPrimary;
            title.Location = new Point(Theme.S(20), Theme.S(14));
            title.Size = new Size(Theme.S(700), Theme.S(30));

            Label sub = new Label();
            string clan = row == null || string.IsNullOrEmpty(row.Clan) ? "—" : row.Clan;
            string reason = row == null ? "—" : row.BanReasonText;
            sub.Text = "军团：" + clan + " · 同场 " + (row == null ? 0 : row.Total) + " 次（敌方 " + (row == null ? 0 : row.Enemy)
                + " / 队友 " + (row == null ? 0 : row.Ally) + "）· 封禁日期：" + (row == null ? "—" : row.BanDayText) + " · 原因：" + reason;
            sub.Font = Theme.Cached(9f);
            sub.ForeColor = Theme.TextSecondary;
            sub.Location = new Point(Theme.S(22), Theme.S(46));
            sub.Size = new Size(Theme.S(730), Theme.S(22));

            BanBattlesList list = new BanBattlesList();
            List<object> data = new List<object>();
            if (row != null)
            {
                foreach (BattleRecord b in row.Battles)
                {
                    if (b == null) continue;
                    int myTeam = b.RecorderTeam > 0 ? b.RecorderTeam : 1;
                    int team = 0;
                    string tank = "";
                    foreach (PlayerEntry p in b.Players)
                    {
                        if (p != null && string.Equals(p.Name, row.Name, StringComparison.OrdinalIgnoreCase))
                        {
                            team = p.Team;
                            tank = p.Tank;
                            break;
                        }
                    }
                    BanBattleRef r = new BanBattleRef();
                    r.Battle = b;
                    r.IsEnemy = team > 0 && team != myTeam;
                    r.Tank = tank;
                    data.Add(r);
                }
            }
            list.Bounds = new Rectangle(Theme.S(20), Theme.S(80), Theme.S(740), Theme.S(450));
            list.SetRows(data);


            FlatButton btnClose = new FlatButton();
            btnClose.Primary = true;
            btnClose.Text = "关闭";
            btnClose.Size = new Size(Theme.S(90), Theme.S(34));
            btnClose.Location = new Point(ClientSize.Width - Theme.S(20) - Theme.S(90), ClientSize.Height - Theme.S(48));
            btnClose.Click += delegate { Close(); };

            Controls.Add(title);
            Controls.Add(sub);
            Controls.Add(list);
            Controls.Add(btnClose);
            Shown += delegate { Native.DarkTitleBar(this); Program.EnableEscClose(this); };
            ResumeLayout(false);
        }
    }
    /// <summary>查看某个封禁批次（同一天）的完整名单，数据来自本机封号库。</summary>
    public sealed class BanBatchForm : Form
    {
        private readonly List<BanRow> _rows;
        private BanBatchList _listCtl;
        private System.Windows.Forms.Timer _oujDebounce;
        private System.Windows.Forms.Timer _oujSortTimer;
        private int _oujPending;
        private bool _queryAllMode;
        private bool _isLatest;
        private bool _allQuerying;
        private bool _clanFetching;
        private Label _hint;
        private string _day = "";

        public BanBatchForm(BanInfo source, List<BanRow> rows, Action<string> onClanClick = null, string latestDay = "")
        {
            _rows = rows;
            _day = source == null || string.IsNullOrEmpty(source.Day) ? "" : source.Day;
            _queryAllMode = rows.Count > 0 && !string.IsNullOrEmpty(latestDay) && string.Equals(_day, latestDay, StringComparison.Ordinal);
            _isLatest = _queryAllMode;
            SuspendLayout();
            Text = "封禁批次名单";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.WindowBg;
            ClientSize = new Size(Theme.S(720), Theme.S(720));
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = Theme.Cached(9.5f);

            string day = source == null || string.IsNullOrEmpty(source.Day) ? "—" : source.Day;
            Label title = new Label();
            title.Text = day + " 封禁批次名单";
            title.Font = Theme.Cached(14f, FontStyle.Bold);
            title.ForeColor = Theme.TextPrimary;
            title.Location = new Point(Theme.S(20), Theme.S(16));
            title.Size = new Size(Theme.S(660), Theme.S(32));

            Label sub = new Label();
            string reason = source == null || string.IsNullOrEmpty(source.Reason) ? "—" : source.Reason;
            string duration = source == null || string.IsNullOrEmpty(source.Duration) ? "—" : source.Duration;
            sub.Text = "共 " + rows.Count + " 人 · 原因：" + reason + " · 时长：" + duration
                + (_isLatest ? " · 最新批次：手动点「查询全部偶游效率」后才查询" : " · 历史批次：仅显示封禁名单");
            sub.Font = Theme.Cached(9f);
            sub.ForeColor = Theme.TextSecondary;
            sub.Location = new Point(Theme.S(22), Theme.S(50));
            sub.Size = new Size(Theme.S(670), Theme.S(22));

            BanBatchList listCtl = new BanBatchList();
            listCtl.Bounds = new Rectangle(Theme.S(20), Theme.S(84), Theme.S(680), Theme.S(486));
            _listCtl = listCtl;
            listCtl.ShowExtra = _isLatest;
            List<object> data = new List<object>();
            foreach (BanRow row in rows) data.Add(row);
            listCtl.SetRows(data);
            listCtl.ScrollChanged += delegate { if (_isLatest) ScheduleVisibleOuj(); };

            Label hint = new Label();
            hint.Text = rows.Count == 0
                ? "本机封号库中没有这个批次的记录；可点「打开官方公示」到官网查看该批次名单。"
                : (_isLatest
                    ? "这是最新封禁批次：点「查询全部偶游效率」才会查询全部人员；查完后按效率从高到低排序，可导出 Excel。"
                    : "历史批次：仅展示封禁名单（昵称/原因/时长/日期），不查询偶游、不补军团；可复制昵称或打开官方公示。");
            _hint = hint;
            hint.Font = Theme.Cached(8.5f);
            hint.ForeColor = Theme.TextMuted;
            hint.Location = new Point(Theme.S(20), Theme.S(580));
            hint.Size = new Size(Theme.S(680), Theme.S(22));

            int btnY = Theme.S(600);
            FlatButton btnCopy = new FlatButton();
            btnCopy.Text = "复制全部昵称";
            btnCopy.Size = new Size(Theme.S(140), Theme.S(34));
            btnCopy.Location = new Point(Theme.S(20), btnY);
            btnCopy.Click += delegate
            {
                try
                {
                    StringBuilder sb = new StringBuilder();
                    foreach (BanRow row in rows) sb.AppendLine(row.Ban.Nickname);
                    Clipboard.SetText(sb.ToString());
                    hint.Text = "已复制 " + rows.Count + " 个昵称到剪贴板。";
                }
                catch (Exception ex) { hint.Text = "复制失败：" + ex.Message; }
            };

            FlatButton btnOfficial = new FlatButton();
            btnOfficial.Text = "打开官方公示";
            btnOfficial.Size = new Size(Theme.S(130), Theme.S(34));
            btnOfficial.Location = new Point(Theme.S(170), btnY);
            btnOfficial.Click += delegate
            {
                try { Process.Start(new ProcessStartInfo(BanUpdater.ListUrl) { UseShellExecute = true }); }
                catch { }
            };

            FlatButton btnOuj = new FlatButton();
            btnOuj.Text = "查询可见行偶游效率";
            btnOuj.Size = new Size(Theme.S(190), Theme.S(34));
            btnOuj.Location = new Point(Theme.S(310), btnY);
            btnOuj.Click += delegate { QueryVisibleOuj(true); hint.Text = "正在查询当前可见行的偶游效率…"; };

            int btnY2 = btnY + Theme.S(44);
            FlatButton btnClan = new FlatButton();
            btnClan.Text = "官网补军团(可见行)";
            btnClan.Size = new Size(Theme.S(180), Theme.S(34));
            btnClan.Location = new Point(Theme.S(510), btnY);
            btnClan.Click += delegate { SupplementClansVisible(); };
            btnClan.Visible = false;

            FlatButton btnAllOuj = new FlatButton();
            btnAllOuj.Text = "查询全部偶游效率";
            btnAllOuj.Size = new Size(Theme.S(170), Theme.S(34));
            btnAllOuj.Location = new Point(Theme.S(510), btnY);
            btnAllOuj.Click += delegate { QueryAllOuj(); hint.Text = "正在查询全部人员的偶游效率…"; };

            FlatButton btnSort = new FlatButton();
            btnSort.Text = "按偶游战力排序";
            btnSort.Size = new Size(Theme.S(150), Theme.S(34));
            btnSort.Location = new Point(Theme.S(20), btnY2);
            btnSort.Click += delegate { ApplyOujSort(); hint.Text = "已按偶游战力重新排序。"; };

            FlatButton btnExport = new FlatButton();
            btnExport.Text = "导出 Excel";
            btnExport.Size = new Size(Theme.S(130), Theme.S(34));
            btnExport.Location = new Point(Theme.S(180), btnY2);
            btnExport.Click += delegate { ExportExcel(); };


            FlatButton btnClose = new FlatButton();
            btnClose.Primary = true;
            btnClose.Text = "关闭";
            btnClose.Size = new Size(Theme.S(90), Theme.S(34));
            btnClose.Location = new Point(ClientSize.Width - Theme.S(20) - Theme.S(90), _isLatest ? btnY2 : btnY);
            btnClose.Click += delegate { Close(); };

            Controls.Add(title);
            Controls.Add(sub);
            Controls.Add(listCtl);
            Controls.Add(hint);
            Controls.Add(btnCopy);
            Controls.Add(btnOfficial);
            if (_isLatest)
            {
                Controls.Add(btnOuj);
                Controls.Add(btnAllOuj);
                Controls.Add(btnClan);
                Controls.Add(btnSort);
                Controls.Add(btnExport);
            }
            Controls.Add(btnClose);
            Shown += delegate { Native.DarkTitleBar(this); Program.EnableEscClose(this); };
            ResumeLayout(false);
        }

        private void SupplementClansVisible()
        {
            if (_clanFetching || _listCtl == null || _rows == null || _rows.Count == 0) return;
            int first = Math.Max(0, _listCtl.VisibleFirstRow);
            int last = Math.Min(_rows.Count - 1, _listCtl.VisibleLastRow);
            List<BanRow> targets = new List<BanRow>();
            for (int i = first; i <= last && i < _rows.Count; i++)
            {
                BanRow row = _rows[i];
                if (row != null && row.Ban != null && string.IsNullOrEmpty(row.Clan)) targets.Add(row);
            }
            if (targets.Count == 0)
            {
                if (_hint != null) _hint.Text = "当前可见行都已有军团信息（或已尝试过）。";
                return;
            }
            _clanFetching = true;
            int total = targets.Count;
            if (_hint != null) _hint.Text = "正在用官网页面补全军团：0 / " + total + "（每个玩家约 5-15 秒，请稍候）…";
            Thread th = new Thread(delegate()
            {
                int done = 0;
                foreach (BanRow row in targets)
                {
                    string msg;
                    string clan = PlayerClanService.Fetch(row.Ban.Nickname, out msg);
                    done++;
                    try
                    {
                        int d = done;
                        BeginInvoke((MethodInvoker)delegate
                        {
                            if (IsDisposed) return;
                            if (!string.IsNullOrEmpty(clan)) row.Clan = clan;
                            if (_listCtl != null) _listCtl.Invalidate();
                            if (_hint != null) _hint.Text = "正在用官网页面补全军团：" + d + " / " + total
                                + (string.IsNullOrEmpty(clan) ? "（该玩家未解析到）" : "（" + row.Ban.Nickname + " → " + clan + "）");
                        });
                    }
                    catch { }
                }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _clanFetching = false;
                        if (_hint != null) _hint.Text = "官网补军团完成：本次处理 " + total + " 行（解析到的已填入军团列，结果已缓存）。";
                    });
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }

        private void ExportExcel()
        {
            try
            {
                SaveFileDialog dlg = new SaveFileDialog();
                dlg.Filter = "Excel 工作簿 (*.xlsx)|*.xlsx";
                dlg.FileName = "封禁名单_" + (string.IsNullOrEmpty(_day) ? "batch" : _day) + ".xlsx";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                List<string[]> rows = new List<string[]>();
                rows.Add(new string[] { "序号", "昵称", "军团", "偶游效率", "本机效率", "封禁原因", "封禁时长", "封禁日期" });
                for (int i = 0; i < _rows.Count; i++)
                {
                    BanRow r = _rows[i];
                    if (r == null || r.Ban == null) continue;
                    rows.Add(new string[]
                    {
                        (i + 1).ToString(),
                        r.Ban.Nickname,
                        r.Clan == null ? "" : r.Clan,
                        r.OujPower >= 0 ? r.OujPower.ToString() : "",
                        r.Power >= 0 ? r.Power.ToString() : "",
                        r.Ban.Reason == null ? "" : r.Ban.Reason,
                        r.Ban.Duration == null ? "" : r.Ban.Duration,
                        r.Ban.Day == null ? "" : r.Ban.Day
                    });
                }
                XlsxWriter.Write(dlg.FileName, "封禁名单", rows);
                if (_hint != null) _hint.Text = "已导出 Excel：" + dlg.FileName;
                Program.RunLog("ban batch excel exported " + dlg.FileName + " rows=" + rows.Count);
            }
            catch (Exception ex)
            {
                if (_hint != null) _hint.Text = "导出失败：" + ex.Message;
            }
        }

        private void QueryAllOuj()
        {
            if (_allQuerying || _rows == null || _rows.Count == 0) return;
            _allQuerying = true;
            List<BanRow> snapshot = new List<BanRow>(_rows);
            int total = snapshot.Count;
            if (_hint != null) _hint.Text = "正在查询全部 " + total + " 人的偶游效率（有缓存的会立刻完成，请稍候）…";
            Thread th = new Thread(delegate()
            {
                int done = 0;
                foreach (BanRow row in snapshot)
                {
                    if (row == null || row.Ban == null) { done++; continue; }
                    if (row.OujPower < 0)
                    {
                        try
                        {
                            ManualResetEvent ev = new ManualResetEvent(false);
                            BanRow captured = row;
                            OujPowerService.Request(captured.Ban.Nickname, captured.Ban.Wgid, delegate(string n, int p)
                            {
                                captured.OujPower = p;
                                captured.OujLoading = false;
                                try { ev.Set(); } catch { }
                            });
                            ev.WaitOne(25000);
                            try { ev.Close(); } catch { }
                        }
                        catch { }
                    }
                    done++;
                    try
                    {
                        int d = done; int t = total;
                        BeginInvoke((MethodInvoker)delegate
                        {
                            if (IsDisposed) return;
                            if (_hint != null) _hint.Text = "正在查询偶游效率：" + d + " / " + t + "（有缓存的会立刻完成）";
                            if (_listCtl != null) _listCtl.Invalidate();
                        });
                    }
                    catch { }
                }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _allQuerying = false;
                        if (IsDisposed) return;
                        ApplyOujSort();
                        if (_hint != null) _hint.Text = "已完成 " + total + " 人的偶游效率查询，并按效率从高到低排序（结果已缓存）。";
                    });
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }
        private void ScheduleOujSort()
        {
            try
            {
                if (_oujSortTimer == null)
                {
                    _oujSortTimer = new System.Windows.Forms.Timer();
                    _oujSortTimer.Interval = 350;
                    _oujSortTimer.Tick += delegate
                    {
                        _oujSortTimer.Stop();
                        ApplyOujSort();
                    };
                }
                _oujSortTimer.Stop();
                _oujSortTimer.Start();
            }
            catch { }
        }

        private void ApplyOujSort()
        {
            try
            {
                if (_rows == null || _listCtl == null) return;
                int known = 0;
                foreach (BanRow r in _rows) if (r != null && r.OujPower >= 0) known++;
                if (known == 0) return;
                _rows.Sort(delegate(BanRow a, BanRow c)
                {
                    int pa = a == null ? -1 : a.OujPower;
                    int pc = c == null ? -1 : c.OujPower;
                    if (pa >= 0 && pc >= 0)
                    {
                        if (pa != pc) return pc - pa;
                    }
                    else if (pa >= 0) return -1;
                    else if (pc >= 0) return 1;
                    int la = a == null ? -1 : a.Power;
                    int lc = c == null ? -1 : c.Power;
                    if (la != lc)
                    {
                        if (la < 0) return 1;
                        if (lc < 0) return -1;
                        return lc - la;
                    }
                    string na = a == null || a.Ban == null ? "" : a.Ban.Nickname;
                    string nc = c == null || c.Ban == null ? "" : c.Ban.Nickname;
                    return string.Compare(na, nc, StringComparison.OrdinalIgnoreCase);
                });
                List<object> data = new List<object>(_rows.Count);
                foreach (BanRow r in _rows) data.Add(r);
                _listCtl.ReorderRows(data);
                if (_hint != null) _hint.Text = "已按偶游战力重新排序：已查到偶游数据的 " + known + " 行排最前，其余按本机效率排序。";
                Program.RunLog("ban batch ouj sorted known=" + known + " total=" + _rows.Count);
            }
            catch { }
        }
        private void ScheduleVisibleOuj()
        {
            try
            {
                if (_oujDebounce == null)
                {
                    _oujDebounce = new System.Windows.Forms.Timer();
                    _oujDebounce.Interval = 700;
                    _oujDebounce.Tick += delegate
                    {
                        _oujDebounce.Stop();
                        QueryVisibleOuj();
                    };
                }
                _oujDebounce.Stop();
                _oujDebounce.Start();
            }
            catch { }
        }

        private void QueryVisibleOuj()
        {
            QueryVisibleOuj(false);
        }

        private void QueryVisibleOuj(bool force)
        {
            if (_allQuerying) return;
            if (_listCtl == null || _rows == null || _rows.Count == 0) return;
            int first = Math.Max(0, _listCtl.VisibleFirstRow);
            int last = Math.Min(_rows.Count - 1, _listCtl.VisibleLastRow);
            int requested = 0;
            for (int i = first; i <= last && i < _rows.Count; i++)
            {
                BanRow row = _rows[i];
                if (row == null || row.Ban == null) continue;
                if (row.OujLoading) continue;
                if (!force && row.OujPower >= 0) continue;
                row.OujLoading = true;
                requested++;
                _oujPending++;
                BanRow captured = row;
                OujPowerService.Request(captured.Ban.Nickname, captured.Ban.Wgid, delegate(string nick, int power)
                {
                    try
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            if (IsDisposed) return;
                            captured.OujLoading = false;
                            captured.OujPower = power;
                            if (_listCtl != null) _listCtl.Invalidate();
                            if (_oujPending > 0) _oujPending--;
                            if (_oujPending <= 0) ScheduleOujSort();
                        });
                    }
                    catch { }
                }, force);
            }
            if (_listCtl != null) _listCtl.Invalidate();
            if (requested > 0 && _hint != null)
            {
                _hint.Text = "正在查询当前可见行的偶游效率（第 " + (first + 1) + "-" + (last + 1) + " 行，共 " + requested + " 个）…";
            }
            Program.RunLog("ban batch ouj visible rows " + (first + 1) + "-" + (last + 1) + " requested=" + requested);
            if (_oujPending <= 0) ScheduleOujSort();
        }
    }
    public sealed class PlayerInfoForm : Form
    {
        private const string MockJson = "{\"status\":\"ok\",\"data\":{\"frags_max\":11,\"random_battles_count\":83522,\"frags_count\":118305,\"assisted_max\":17371,\"battles_count\":83522,\"damage_max\":11474,\"blocked_max\":11970,\"xp_max\":4540,\"wins_ratio\":57.0,\"xp_per_battle_average\":908,\"damage_per_battle_average\":2216,\"battle_avg_assisted\":436,\"battle_avg_blocked\":341,\"wtr\":11193}}";
        private const string MockOujHtml = "<html><body><div>更新时间：2026-11-16 05:32</div><div>战斗力 1766</div><div>胜率 63%</div><div>标准模式 胜 950 负 550 总 1500</div><div>命中率 77%</div><div>出战等级 9.8级</div><div>杀伤 3741</div><div>经验 812</div><div>击毁 1.86</div><div>占领 0.39</div><div>防守 0.26</div><div>发现 1.27</div><div>盒子评价 控场大师，战场动态了如指掌</div></body></html>";
        private static readonly Dictionary<string, Dictionary<string, object>> CacheOfficial =
            new Dictionary<string, Dictionary<string, object>>();
        private static readonly Dictionary<string, OujStats> CacheOuj =
            new Dictionary<string, OujStats>();
        private sealed class CacheEntry
        {
            public string Json = "";
            public long Ticks;
        }
        private static Dictionary<string, CacheEntry> _diskCache;
        private static readonly object DiskCacheSync = new object();
        private const int OfficialCacheFreshHours = 6;
        private const int OfficialCooldownSeconds = 600;
        private const int OfficialAutoIntervalSeconds = 45;
        private static DateTime _lastOfficialAttemptUtc = DateTime.MinValue;
        private static DateTime _officialCoolUntil = DateTime.MinValue;
        private static bool _officialCoolLoaded;

        private static string CooldownPath()
        {
            try { return Path.Combine(Program.DataDir(), "official_cooldown.txt"); }
            catch { return null; }
        }

        private static void LoadOfficialCooldown()
        {
            if (_officialCoolLoaded) return;
            _officialCoolLoaded = true;
            try
            {
                string p = CooldownPath();
                if (p != null && File.Exists(p))
                {
                    long ticks;
                    if (long.TryParse(File.ReadAllText(p).Trim(), out ticks))
                    {
                        DateTime until = new DateTime(ticks, DateTimeKind.Utc);
                        if (until > DateTime.UtcNow) _officialCoolUntil = until;
                    }
                }
            }
            catch { }
        }

        private static bool IsOfficialCooling()
        {
            LoadOfficialCooldown();
            return DateTime.UtcNow < _officialCoolUntil;
        }

        private static int OfficialCoolSecondsLeft()
        {
            LoadOfficialCooldown();
            double s = (_officialCoolUntil - DateTime.UtcNow).TotalSeconds;
            return s > 0 ? (int)s : 0;
        }

        private static void EnterOfficialCooldown(int seconds)
        {
            _officialCoolUntil = DateTime.UtcNow.AddSeconds(seconds);
            try
            {
                string p = CooldownPath();
                if (p != null) File.WriteAllText(p, _officialCoolUntil.Ticks.ToString());
            }
            catch { }
            Program.RunLog("official cooldown " + seconds + "s");
        }

        private static string CachePath()
        {
            try
            {
                string path = Path.Combine(Program.DataDir(), "official_cache.txt");
                try
                {
                    string legacy = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "official_cache.txt");
                    if (!File.Exists(path) && File.Exists(legacy)) File.Copy(legacy, path, true);
                }
                catch { }
                return path;
            }
            catch { return null; }
        }

        private static Dictionary<string, CacheEntry> GetDiskCache()
        {
            lock (DiskCacheSync)
            {
                if (_diskCache != null) return _diskCache;
                _diskCache = new Dictionary<string, CacheEntry>(StringComparer.OrdinalIgnoreCase);
                try
                {
                    string p = CachePath();
                    if (p != null && File.Exists(p))
                    {
                        foreach (string line in File.ReadAllLines(p, Encoding.UTF8))
                        {
                            string[] parts = line.Split('\t');
                            if (parts.Length < 2 || parts[0].Length == 0) continue;
                            try
                            {
                                CacheEntry e = new CacheEntry();
                                e.Json = Encoding.UTF8.GetString(Convert.FromBase64String(parts[1]));
                                if (parts.Length >= 3)
                                {
                                    long t;
                                    if (long.TryParse(parts[2], out t)) e.Ticks = t;
                                }
                                _diskCache[parts[0]] = e;
                            }
                            catch { }
                        }
                    }
                }
                catch { }
                return _diskCache;
            }
        }

        private static void SaveDiskCache(string accountId, string json)
        {
            if (string.IsNullOrEmpty(accountId) || string.IsNullOrEmpty(json)) return;
            try
            {
                Dictionary<string, CacheEntry> c = GetDiskCache();
                CacheEntry e = new CacheEntry();
                e.Json = json;
                e.Ticks = DateTime.UtcNow.Ticks;
                c[accountId] = e;
                string p = CachePath();
                if (p == null) return;
                StringBuilder sb = new StringBuilder();
                foreach (KeyValuePair<string, CacheEntry> kv in c)
                {
                    sb.Append(kv.Key).Append('\t')
                      .Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(kv.Value.Json))).Append('\t')
                      .Append(kv.Value.Ticks.ToString())
                      .Append("\r\n");
                }
                File.WriteAllText(p, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        private readonly PlayerEntry _player;
        private readonly string _side;
        private string _accountId;
        private readonly bool _selfAccount;
        private Label _hint;
        private StatsPanel _statsOfficial;
        private StatsPanel _statsOuj;
        private InfoTable _infoTable;
        private bool _accountLookupRunning;

        public PlayerInfoForm(PlayerEntry player, string side, string accountId, string extraInfo = null, bool selfAccount = false,
            Action<string> onClanClick = null, Action<BanInfo> onBanClick = null)
        {
            _player = player;
            _side = side;
            _accountId = accountId;
            _selfAccount = selfAccount;
            SuspendLayout();
            Text = "玩家信息";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.WindowBg;
            ClientSize = new Size(Theme.S(680), Theme.S(780));
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = Theme.Cached(9.5f);

            Label name = new Label();
            name.Text = player.Name;
            name.AutoSize = false;
            name.Font = Theme.Cached(14f, FontStyle.Bold);
            name.ForeColor = Theme.TextPrimary;
            name.Location = new Point(Theme.S(20), Theme.S(16));
            name.Size = new Size(Theme.S(620), Theme.S(30));
            name.TextAlign = ContentAlignment.MiddleLeft;

            string sub = "";
            if (!string.IsNullOrEmpty(player.Clan)) sub = player.Clan;
            if (!selfAccount && !string.IsNullOrEmpty(player.Tank)) sub += (sub.Length > 0 ? "   ·   " : "") + player.Tank;
            if (!string.IsNullOrEmpty(_side)) sub += (sub.Length > 0 ? "   ·   " : "") + _side;
            Label subLabel = new Label();
            subLabel.Text = sub;
            subLabel.AutoSize = false;
            subLabel.Font = Theme.Cached(9f);
            subLabel.ForeColor = Theme.TextSecondary;
            subLabel.Location = new Point(Theme.S(22), Theme.S(48));
            subLabel.Size = new Size(Theme.S(620), Theme.S(22));

            ChipControl badge = new ChipControl();
            if (player.Banned)
            {
                badge.Text = "封号名单中";
                badge.ChipBack = Theme.DangerBg;
                badge.ChipFore = Theme.DangerText;
            }
            else
            {
                badge.Text = "未封号";
                badge.ChipBack = Color.FromArgb(36, 70, 56);
                badge.ChipFore = Theme.Friendly;
            }
            badge.Bounds = new Rectangle(Theme.S(20), Theme.S(74), Theme.S(120), Theme.S(24));
            if (player.Banned && player.Ban != null && onBanClick != null)
            {
                badge.Cursor = Cursors.Hand;
                badge.Click += delegate { try { onBanClick(player.Ban); } catch { } };
            }

            InfoTable table = new InfoTable();
            _infoTable = table;
            table.Rows.Add(new string[] { "账号ID", string.IsNullOrEmpty(_accountId) ? "—" : _accountId });
            table.Rows.Add(new string[] { "军团", string.IsNullOrEmpty(player.Clan) ? "—" : player.Clan });
            if (!selfAccount)
            {
                table.Rows.Add(new string[] { "本场坦克", string.IsNullOrEmpty(player.Tank) ? "—" : player.Tank });
                table.Rows.Add(new string[] { "匹配依据", player.Banned ? (player.MatchedByAccount ? "账号ID" : "昵称") : "—" });
            }
            if (player.Banned)
            {
                table.Rows.Add(new string[] { "封禁原因", string.IsNullOrEmpty(player.Ban.Reason) ? "—" : player.Ban.Reason });
                table.Rows.Add(new string[] { "封禁时长", string.IsNullOrEmpty(player.Ban.Duration) ? "—" : player.Ban.Duration });
                table.Rows.Add(new string[] { "封禁日期", string.IsNullOrEmpty(player.Ban.Day) ? "—" : player.Ban.Day });
            }
            if (!string.IsNullOrEmpty(extraInfo)) table.Rows.Add(new string[] { "本机战绩", extraInfo });
            table.Bounds = new Rectangle(Theme.S(20), Theme.S(110), Theme.S(640), Theme.S(24) * table.Rows.Count);
            int statsY = Theme.S(110) + Theme.S(24) * table.Rows.Count + Theme.S(14);
            _statsOfficial = new StatsPanel();
            _statsOfficial.Title = "官方战绩（wotgame.cn）";
            _statsOfficial.Status = "正在查询…";
            _statsOfficial.Bounds = new Rectangle(Theme.S(20), statsY, Theme.S(640), Theme.S(170));

            int oujY = statsY + Theme.S(170) + Theme.S(12);
            _statsOuj = new StatsPanel();
            _statsOuj.Title = "偶游效率（wotbox.ouj.com）";
            _statsOuj.Status = "正在查询…";
            _statsOuj.Bounds = new Rectangle(Theme.S(20), oujY, Theme.S(640), Theme.S(170));

            _hint = new Label();
            _hint.AutoSize = false;
            _hint.Location = new Point(Theme.S(20), oujY + Theme.S(170) + Theme.S(8));
            _hint.Size = new Size(Theme.S(640), Theme.S(46));
            _hint.ForeColor = Theme.TextMuted;
            _hint.Font = Theme.Cached(8.5f);
            _hint.Text = "数据来自 wotgame.cn 与 wotbox.ouj.com（查询需要联网）。";

            int btnY = ClientSize.Height - Theme.S(48);
            FlatButton btnOfficial = new FlatButton();
            btnOfficial.Text = "浏览器打开官网";
            btnOfficial.Size = new Size(Theme.S(130), Theme.S(34));
            btnOfficial.Location = new Point(Theme.S(20), btnY);
            btnOfficial.Click += delegate { OpenOfficial(); };

            FlatButton btnOuj = new FlatButton();
            btnOuj.Text = "浏览器打开偶游";
            btnOuj.Size = new Size(Theme.S(130), Theme.S(34));
            btnOuj.Location = new Point(Theme.S(158), btnY);
            btnOuj.Click += delegate { OpenOuj(); };

            FlatButton btnRefresh = new FlatButton();
            btnRefresh.Primary = true;
            btnRefresh.Text = "刷新数据";
            btnRefresh.Size = new Size(Theme.S(100), Theme.S(34));
            btnRefresh.Location = new Point(Theme.S(296), btnY);
            btnRefresh.Click += delegate { StartAllFetch(true); };

            FlatButton btnCopy = new FlatButton();
            btnCopy.Text = "复制昵称";
            btnCopy.Size = new Size(Theme.S(100), Theme.S(34));
            btnCopy.Location = new Point(Theme.S(404), btnY);
            btnCopy.Click += delegate { CopyNick(); _hint.Text = "已复制昵称：" + _player.Name; };

            FlatButton btnClose = new FlatButton();
            btnClose.Text = "关闭";
            btnClose.Size = new Size(Theme.S(90), Theme.S(34));
            btnClose.Location = new Point(ClientSize.Width - Theme.S(20) - Theme.S(90), btnY);
            btnClose.Click += delegate { Close(); };

            Controls.Add(name);
            Controls.Add(subLabel);
            Controls.Add(badge);
            Controls.Add(table);
            Controls.Add(_statsOfficial);
            Controls.Add(_statsOuj);
            Controls.Add(_hint);
            Controls.Add(btnOfficial);
            Controls.Add(btnOuj);
            Controls.Add(btnRefresh);
            Controls.Add(btnCopy);
            Controls.Add(btnClose);
            Shown += delegate { Native.DarkTitleBar(this); Program.EnableEscClose(this); StartAllFetch(); };
            ResumeLayout(false);
        }

        private static bool IsClanRow(InfoTable table, int y)
        {
            if (table == null) return false;
            int idx = y / Math.Max(1, table.RowHeight);
            return idx >= 0 && idx < table.Rows.Count && table.Rows[idx].Length > 0 && table.Rows[idx][0] == "军团";
        }

        private void CopyNick()
        {
            try { Clipboard.SetText(_player.Name); }
            catch { }
        }

        private static void OpenUrl(string url)
        {
            try { Process.Start(url); }
            catch
            {
                try { Process.Start("explorer.exe", url); }
                catch { }
            }
        }

        private void OpenOfficial()
        {
            CopyNick();
            string nick = Uri.EscapeDataString(_player.Name == null ? "" : _player.Name);
            OpenUrl("https://wotgame.cn/zh-cn/community/accounts/#wot&at_search=" + nick);
            _hint.Text = "已打开官网玩家查询，并已复制昵称；页面未自动带出时粘贴昵称搜索即可。";
        }

        private void OpenOuj()
        {
            CopyNick();
            OpenUrl("https://wot.ouj.com/zhanji/index.html");
            _hint.Text = "已打开偶游战力查询，并已复制昵称；在查询框粘贴昵称即可查看效率。";
        }

        /// <summary>“我的账号”页：只读取启动时预取/缓存的官方与偶游数据，不联网。</summary>
        private void ShowCachedOnly()
        {
            bool anyOfficial = false;
            if (string.IsNullOrEmpty(_accountId))
            {
                _statsOfficial.Status = "本机回放没有记录账号ID，无法显示官方战绩。";
                _statsOfficial.Invalidate();
            }
            else
            {
                Dictionary<string, object> memo;
                if (CacheOfficial.TryGetValue(_accountId, out memo))
                {
                    ShowOfficialStats(memo);
                    anyOfficial = true;
                }
                else
                {
                    CacheEntry entry;
                    if (GetDiskCache().TryGetValue(_accountId, out entry) && !string.IsNullOrEmpty(entry.Json))
                    {
                        try
                        {
                            JavaScriptSerializer ser = new JavaScriptSerializer();
                            Dictionary<string, object> root = ser.DeserializeObject(entry.Json) as Dictionary<string, object>;
                            object dataObj;
                            Dictionary<string, object> data = root != null && root.TryGetValue("data", out dataObj) ? dataObj as Dictionary<string, object> : null;
                            if (data != null && data.Count > 0)
                            {
                                ShowOfficialStats(data);
                                DateTime at = entry.Ticks > 0 ? new DateTime(entry.Ticks, DateTimeKind.Utc).ToLocalTime() : DateTime.MinValue;
                                _statsOfficial.Status = at == DateTime.MinValue ? "显示启动时缓存的官方战绩。" : ("显示启动时缓存的官方战绩（" + at.ToString("MM-dd HH:mm") + " 更新）。");
                                anyOfficial = true;
                            }
                        }
                        catch { }
                    }
                }
                if (!anyOfficial)
                {
                    _statsOfficial.Status = "我的账号战绩只在启动软件时更新；本次启动尚未获取到官方数据，可关闭软件重开一次。";
                    _statsOfficial.Invalidate();
                }
            }

            string nick = _player == null || _player.Name == null ? "" : _player.Name.Trim();
            string key = string.IsNullOrEmpty(nick) ? ("id:" + _accountId) : ("pn:" + nick);
            OujStats cached;
            if (CacheOuj.TryGetValue(key, out cached))
            {
                ShowOujStats(cached);
            }
            else
            {
                string html;
                long ticks;
                if (OujHtmlCache.TryLoad(key, out html, out ticks))
                {
                    try
                    {
                        OujStats st = OujStats.Parse(html);
                        if (st != null && st.Any)
                        {
                            CacheOuj[key] = st;
                            ShowOujStats(st);
                            _statsOuj.Status = ticks > 0 ? ("显示启动时缓存的偶游效率（" + new DateTime(ticks, DateTimeKind.Utc).ToLocalTime().ToString("MM-dd HH:mm") + " 更新）。") : "显示启动时缓存的偶游效率。";
                        }
                    }
                    catch { }
                }
                else
                {
                    _statsOuj.Status = "我的账号偶游数据只在启动软件时更新；本次启动尚未获取到偶游数据，可关闭软件重开一次。";
                    _statsOuj.Invalidate();
                }
            }
        }

        private void StartAllFetch()
        {
            StartAllFetch(false);
        }

        private void StartAllFetch(bool manual)
        {
            StartOfficialFetch(manual);
            StartOujFetch();
        }

        private void StartOfficialFetch()
        {
            StartOfficialFetch(false);
        }

        /// <summary>用官方 accounts 搜索接口按昵称解析账号ID。</summary>
        private static string ResolveAccountIdByName(string nick)
        {
            AccountSearchResult r = OfficialAccountSearch.Find(nick);
            return r == null ? null : r.Id;
        }
        private void UpdateAccountIdRow()
        {
            if (_infoTable == null || _infoTable.Rows == null || _infoTable.Rows.Count == 0) return;
            _infoTable.Rows[0] = new string[] { "账号ID", string.IsNullOrEmpty(_accountId) ? "—" : _accountId };
            _infoTable.Invalidate();
        }
        private void StartOfficialFetch(bool manual)
        {
            if (string.IsNullOrEmpty(_accountId))
            {
                string nickForLookup = _player == null || _player.Name == null ? "" : _player.Name.Trim();
                if (string.IsNullOrEmpty(nickForLookup))
                {
                    _statsOfficial.Status = "本场回放没有记录账号ID，也没有昵称，无法自动查询官方战绩（可点“浏览器打开官网”）。";
                    _statsOfficial.Invalidate();
                    return;
                }
                if (_accountLookupRunning)
                {
                    _statsOfficial.Status = "正在按昵称查找账号ID…";
                    _statsOfficial.Invalidate();
                    return;
                }
                _accountLookupRunning = true;
                _statsOfficial.Status = "本场回放没有账号ID，正在按昵称查询官方账号…";
                _statsOfficial.Invalidate();
                Thread lookupThread = new Thread(delegate()
                {
                    string id = null;
                    string error = null;
                    try { id = ResolveAccountIdByName(nickForLookup); }
                    catch (Exception ex) { error = ex.Message; }
                    try
                    {
                        BeginInvoke((MethodInvoker)delegate
                        {
                            _accountLookupRunning = false;
                            if (IsDisposed) return;
                            if (!string.IsNullOrEmpty(id))
                            {
                                _accountId = id;
                                UpdateAccountIdRow();
                                Program.RunLog("playerinfo name lookup id=" + id + " nick=" + nickForLookup);
                                StartOfficialFetch(manual);
                            }
                            else
                            {
                                _statsOfficial.Status = error == null
                                    ? "按昵称没有搜到官方账号ID（可点“浏览器打开官网”手动搜索）。"
                                    : ("按昵称查询账号ID失败：" + error);
                                _statsOfficial.Invalidate();
                            }
                        });
                    }
                    catch { _accountLookupRunning = false; }
                });
                lookupThread.IsBackground = true;
                lookupThread.Name = "official-name-lookup";
                lookupThread.Start();
                return;
            }
            Dictionary<string, object> cached;
            if (CacheOfficial.TryGetValue(_accountId, out cached))
            {
                ShowOfficialStats(cached);
                return;
            }
            // 本地磁盘缓存（带时间）：6 小时内直接显示缓存，不再自动请求官网，避免频繁访问被限流
            CacheEntry entry;
            bool hasCache = GetDiskCache().TryGetValue(_accountId, out entry) && !string.IsNullOrEmpty(entry.Json);
            Dictionary<string, object> cachedData = null;
            if (hasCache)
            {
                try
                {
                    JavaScriptSerializer serCache = new JavaScriptSerializer();
                    Dictionary<string, object> rootCache = serCache.DeserializeObject(entry.Json) as Dictionary<string, object>;
                    object dataCache;
                    if (rootCache != null && rootCache.TryGetValue("data", out dataCache))
                    {
                        cachedData = dataCache as Dictionary<string, object>;
                        if (cachedData != null && cachedData.Count > 0)
                        {
                            ShowOfficialStats(cachedData);
                            DateTime at = entry.Ticks > 0 ? new DateTime(entry.Ticks, DateTimeKind.Utc).ToLocalTime() : DateTime.MinValue;
                            string when = at == DateTime.MinValue ? "" : ("（" + at.ToString("MM-dd HH:mm") + " 查询）");
                            _statsOfficial.Status = "显示本地缓存" + when + "，点「刷新数据」可更新。";
                        }
                    }
                }
                catch { }
            }
            if (hasCache && entry.Ticks > 0
                && (DateTime.UtcNow - new DateTime(entry.Ticks, DateTimeKind.Utc)).TotalHours < OfficialCacheFreshHours)
            {
                Program.RunLog("official cache fresh id=" + _accountId + " skip network");
                return;
            }
            if (!manual)
            {
                double since = (DateTime.UtcNow - _lastOfficialAttemptUtc).TotalSeconds;
                if (since < OfficialAutoIntervalSeconds)
                {
                    if (_statsOfficial.Status != null)
                    {
                        _statsOfficial.Status = "官网查询间隔保护中（" + (int)(OfficialAutoIntervalSeconds - since) + " 秒后可再自动查询）；已显示缓存数据。可点「刷新数据」立即查询。";
                        _statsOfficial.Invalidate();
                    }
                    Program.RunLog("official auto skip interval id=" + _accountId + " since=" + (int)since);
                    return;
                }
            }
            _lastOfficialAttemptUtc = DateTime.UtcNow;            if (IsOfficialCooling() && !manual)
            {
                string msg = "官网接口暂时不可用（可能访问过于频繁被临时限制），已暂停自动查询 " + OfficialCoolSecondsLeft()
                    + " 秒；可点「刷新数据」立即重试。";
                _statsOfficial.Status = cachedData == null ? msg : ("显示本地缓存；" + msg);
                _statsOfficial.Invalidate();
                Program.RunLog("official cooling id=" + _accountId + " left=" + OfficialCoolSecondsLeft());
                return;
            }
            if (manual && IsOfficialCooling())
            {
                _officialCoolUntil = DateTime.MinValue;
                try { string cp = CooldownPath(); if (cp != null && File.Exists(cp)) File.Delete(cp); } catch { }
            }
            Program.RunLog("official start id=" + _accountId + " nick=" + (_player == null ? "" : _player.Name) + " manual=" + manual);
            _statsOfficial.Status = "正在从 wotgame.cn 查询官方战绩…";
            _statsOfficial.Invalidate();
            string url = "https://wotgame.cn/wotup/profile/summary/?spa_id=" + Uri.EscapeDataString(_accountId) + "&battle_type=random";
            Thread officialThread = new Thread(delegate()
            {
                string json = null;
                string error = null;
                const int attempts = 2;
                for (int attempt = 1; attempt <= attempts && string.IsNullOrEmpty(json); attempt++)
                {
                    try
                    {
                        WaitOfficialSlot();
                        try
                        {
                            int a = attempt;
                            BeginInvoke((MethodInvoker)delegate
                            {
                                if (!IsDisposed)
                                {
                                    _statsOfficial.Status = "正在从 wotgame.cn 查询官方战绩…（第 " + a + "/" + attempts + " 次尝试，接口响应慢时会重试）";
                                    _statsOfficial.Invalidate();
                                }
                            });
                        }
                        catch { }
                        if (Program.MockStats)
                        {
                            json = MockJson;
                        }
                        else
                        {
                            // 官方接口偶尔会长时间不返回：每次 9 秒超时，避免界面一直卡在“正在查询”
                            json = HttpGet(url, "https://wotgame.cn/zh-cn/community/accounts/", 9000);
                        }
                    }
                    catch (Exception ex)
                    {
                        error = ex.Message;
                        Program.RunLog("official attempt " + attempt + " fail id=" + _accountId + ": " + ex.Message);
                        if (attempt < attempts)
                        {
                            try { Thread.Sleep(2000); } catch { }
                        }
                    }
                }
                Program.RunLog("official result id=" + _accountId + " jsonLen=" + (json == null ? 0 : json.Length) + " err=" + (error ?? ""));
                try { BeginInvoke((MethodInvoker)delegate { OnOfficialDone(json, error); }); }
                catch { }
            });
            officialThread.IsBackground = true;
            officialThread.Start();
        }

        private void OnOfficialDone(string json, string error)
        {
            if (IsDisposed) return;
            Program.DiagLog("official done json=" + (json == null ? 0 : json.Length) + " err=" + (error ?? ""));
            if (string.IsNullOrEmpty(json))
            {
                // 查询失败：进入冷却，避免继续频繁请求官网
                EnterOfficialCooldown(OfficialCooldownSeconds);
                // 如果本地有缓存就继续显示缓存
                CacheEntry ce;
                if (GetDiskCache().TryGetValue(_accountId, out ce) && !string.IsNullOrEmpty(ce.Json))
                {
                    try
                    {
                        JavaScriptSerializer ser = new JavaScriptSerializer();
                        Dictionary<string, object> root = ser.DeserializeObject(ce.Json) as Dictionary<string, object>;
                        object dataObj;
                        if (root != null && root.TryGetValue("data", out dataObj))
                        {
                            Dictionary<string, object> data = dataObj as Dictionary<string, object>;
                            if (data != null && data.Count > 0)
                            {
                                ShowOfficialStats(data);
                                _statsOfficial.Status = "官网查询失败（" + (error == null ? "无响应" : error) + "），已显示本地缓存；已暂停自动查询 "
                                    + (OfficialCooldownSeconds / 60) + " 分钟。";
                                _statsOfficial.Invalidate();
                                return;
                            }
                        }
                    }
                    catch { }
                }
                _statsOfficial.Status = "查询失败：" + (error == null ? "无响应" : error)
                    + "（可能官网访问受限，已暂停自动查询 " + (OfficialCooldownSeconds / 60) + " 分钟）";
                _statsOfficial.Invalidate();
                return;
            }
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
                object dataObj;
                if (root != null && root.TryGetValue("data", out dataObj))
                {
                    Dictionary<string, object> data = dataObj as Dictionary<string, object>;
                    if (data != null && data.Count > 0)
                    {
                        ShowOfficialStats(data);
                        SaveDiskCache(_accountId, json);
                        return;
                    }
                }
                _statsOfficial.Status = "官方没有返回该玩家的战绩数据。";
            }
            catch (Exception ex)
            {
                _statsOfficial.Status = "官方数据解析失败：" + ex.Message;
            }
            _statsOfficial.Invalidate();
        }

        private void ShowOfficialStats(Dictionary<string, object> data)
        {
            CacheOfficial[_accountId] = data;
            _statsOfficial.Cells = new string[][]
            {
                new string[] { "WTR 个人等级", FormatInt(GetInt(data, "wtr")) },
                new string[] { "胜率", GetDouble(data, "wins_ratio").ToString("0.0", CultureInfo.InvariantCulture) + "%" },
                new string[] { "总场次", FormatInt(GetInt(data, "battles_count")) },
                new string[] { "场均伤害", FormatInt(GetInt(data, "damage_per_battle_average")) },
                new string[] { "最高伤害", FormatInt(GetInt(data, "damage_max")) },
                new string[] { "最高击杀", FormatInt(GetInt(data, "frags_max")) },
                new string[] { "场均协助", FormatInt(GetInt(data, "battle_avg_assisted")) },
                new string[] { "场均抵挡", FormatInt(GetInt(data, "battle_avg_blocked")) },
                new string[] { "最高经验", FormatInt(GetInt(data, "xp_max")) },
                new string[] { "场均经验", FormatInt(GetInt(data, "xp_per_battle_average")) },
                new string[] { "累计击杀", FormatInt(GetInt(data, "frags_count")) },
                new string[] { "最高协助", FormatInt(GetInt(data, "assisted_max")) }
            };
            _statsOfficial.Status = "";
            _statsOfficial.Invalidate();
        }

        private void StartOujFetch()
        {
            string nick = _player.Name == null ? "" : _player.Name.Trim();
            if (string.IsNullOrEmpty(nick) && string.IsNullOrEmpty(_accountId))
            {
                _statsOuj.Status = "缺少昵称/账号ID，无法查询偶游效率。";
                _statsOuj.Invalidate();
                return;
            }
            string key = string.IsNullOrEmpty(nick) ? "id:" + _accountId : "pn:" + nick;
            OujStats cached;
            if (CacheOuj.TryGetValue(key, out cached))
            {
                ShowOujStats(cached);
                return;
            }
            _statsOuj.Status = "正在从 wotbox.ouj.com 查询偶游效率…";
            _statsOuj.Invalidate();
            string url;
            bool byAccount = !string.IsNullOrEmpty(_accountId);
            if (byAccount)
                url = "https://wotbox.ouj.com/wotbox/index.php?r=default/index&pid=" + Uri.EscapeDataString(_accountId)
                    + "&_t=" + DateTime.UtcNow.Ticks.ToString();
            else
                url = "https://wotbox.ouj.com/wotbox/index.php?r=default/index&pn=" + Uri.EscapeDataString(nick)
                    + "&_t=" + DateTime.UtcNow.Ticks.ToString();
            Thread oujThread = new Thread(delegate()
            {
                string html = null;
                string error = null;
                try
                {
                    html = Program.MockOuj ? MockOujHtml : OujPowerService.FetchHtml(url);
                }
                catch (Exception ex) { error = ex.Message; }
                try { BeginInvoke((MethodInvoker)delegate { OnOujDone(key, nick, byAccount, html, error); }); }
                catch { }
            });
            oujThread.IsBackground = true;
            oujThread.Start();
        }

        private void OnOujDone(string key, string requestedNick, bool byAccount, string html, string error)
        {
            if (IsDisposed) return;
            if (string.IsNullOrEmpty(html))
            {
                string em = error == null ? "无响应" : error;
                if (em.IndexOf("403", StringComparison.Ordinal) >= 0 || em.IndexOf("限流", StringComparison.Ordinal) >= 0 || em.IndexOf("冷却", StringComparison.Ordinal) >= 0)
                {
                    _statsOuj.Status = "偶游站点暂时拦截了本机访问（浏览器直接查询也会显示 Forbidden），请约 30 分钟后再点「刷新数据」；期间可点「浏览器打开偶游」手动查看。";
                }
                else
                {
                    _statsOuj.Status = "查询失败：" + em;
                }
                _statsOuj.Invalidate();
                return;
            }
            OujStats s = OujStats.Parse(html);
            Program.DiagLog(string.Format("ouj parsed page={0} any={1} power={2}/{3} wr={4}/{5} record={6} {7}/{8}/{9} hit={10}/{11} level={12}/{13} dmg={14}/{15} xp={16}/{17} frags={18}/{19} spot={20}/{21}",
                s.DisplayedName, s.Any, s.HasPower, s.Power, s.HasWinRate, s.WinRate, s.HasRecord, s.Wins, s.Losses, s.Total,
                s.HasHitRate, s.HitRate, s.HasLevel, s.AvgLevel, s.HasDamage, s.Damage, s.HasXp, s.Xp,
                s.HasFrags, s.Frags, s.HasSpot, s.Spot));
            if (!byAccount && !OujStats.NameMatches(s.DisplayedName, requestedNick))
            {
                Program.NetLog("dialog ouj mismatch: want=" + (requestedNick ?? "") + " got=" + s.DisplayedName);
                _statsOuj.Status = "偶游返回的页面与玩家不符（可能被网络代理缓存），请点「刷新数据」重试。";
                _statsOuj.Invalidate();
                return;
            }
            if (!s.Any)
            {
                _statsOuj.Status = "未解析到偶游数据（可能该玩家没有盒子记录，或页面结构变化）。";
                _statsOuj.Invalidate();
                return;
            }
            CacheOuj[key] = s;
            ShowOujStats(s);
        }

        private void ShowOujStats(OujStats s)
        {
            List<string[]> cells = new List<string[]>();
            cells.Add(new string[] { "战斗力", s.HasPower ? s.Power.ToString(CultureInfo.InvariantCulture) : "—" });
            cells.Add(new string[] { "近期胜率", s.HasWinRate ? s.WinRate.ToString("0.#", CultureInfo.InvariantCulture) + "%" : "—" });
            cells.Add(new string[] { "标准模式 胜/负", s.HasRecord ? s.Wins.ToString(CultureInfo.InvariantCulture) + "/" + s.Losses.ToString(CultureInfo.InvariantCulture) : "—" });
            cells.Add(new string[] { "近1500场场次", s.HasRecord ? s.Total.ToString(CultureInfo.InvariantCulture) : "—" });
            cells.Add(new string[] { "命中率", s.HasHitRate ? s.HitRate.ToString(CultureInfo.InvariantCulture) + "%" : "—" });
            cells.Add(new string[] { "出战等级", s.HasLevel ? s.AvgLevel.ToString("0.#", CultureInfo.InvariantCulture) + "级" : "—" });
            cells.Add(new string[] { "场均杀伤", s.HasDamage ? FormatInt(s.Damage) : "—" });
            cells.Add(new string[] { "场均经验", s.HasXp ? FormatInt(s.Xp) : "—" });
            cells.Add(new string[] { "场均击毁", s.HasFrags ? s.Frags.ToString("0.00", CultureInfo.InvariantCulture) : "—" });
            cells.Add(new string[] { "场均发现", s.HasSpot ? s.Spot.ToString("0.00", CultureInfo.InvariantCulture) : "—" });
            _statsOuj.Cells = cells.ToArray();
            _statsOuj.Status = "";
            _statsOuj.Invalidate();
            Program.DiagLog("ouj cells=" + cells.Count);
            string note = "偶游数据";
            if (!string.IsNullOrEmpty(s.UpdateTime)) note += "更新于 " + s.UpdateTime;
            if (!string.IsNullOrEmpty(s.Comment)) note += " · " + s.Comment;
            _hint.Text = note;
        }

        private static int GetInt(Dictionary<string, object> data, string key)
        {
            object v;
            if (data == null || !data.TryGetValue(key, out v) || v == null) return 0;
            try
            {
                if (v is int) return (int)v;
                if (v is long) return (int)(long)v;
                if (v is decimal) return (int)(decimal)v;
                if (v is double) return (int)(double)v;
                int r;
                if (int.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), out r)) return r;
            }
            catch { }
            return 0;
        }

        private static double GetDouble(Dictionary<string, object> data, string key)
        {
            object v;
            if (data == null || !data.TryGetValue(key, out v) || v == null) return 0;
            try
            {
                if (v is double) return (double)v;
                if (v is decimal) return (double)(decimal)v;
                if (v is int) return (int)v;
                if (v is long) return (long)v;
                double r;
                if (double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out r)) return r;
            }
            catch { }
            return 0;
        }

        private static string FormatInt(int v)
        {
            return v.ToString("N0", CultureInfo.InvariantCulture);
        }

        private static readonly object OfficialGate = new object();
        private static DateTime _lastOfficialAt = DateTime.MinValue;

        /// <summary>官方战绩查询节流：两次请求之间至少间隔 1.5 秒，避免连续查询触发官网限流。</summary>
        public static void WaitOfficialSlot()
        {
            lock (OfficialGate)
            {
                int wait = 1500 - (int)(DateTime.UtcNow - _lastOfficialAt).TotalMilliseconds;
                if (wait > 0)
                {
                    try { Thread.Sleep(wait); } catch { }
                }
                _lastOfficialAt = DateTime.UtcNow;
            }
        }

        private static string HttpGet(string url, string referer)
        {
            return HttpGet(url, referer, 12000);
        }

        private static string HttpGet(string url, string referer, int timeoutMs)
        {
            try
            {
                return DoHttpGet(url, referer, timeoutMs);
            }
            catch (Exception first)
            {
                // 有些网络环境会拦截带 Referer 的请求，做一个不带 Referer 的重试
                try { return DoHttpGet(url, null, timeoutMs); }
                catch { throw first; }
            }
        }

        private static string DoHttpGet(string url, string referer)
        {
            return DoHttpGet(url, referer, 12000);
        }

        private static string DoHttpGet(string url, string referer, int timeoutMs)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36";
            req.Accept = "text/html,application/xhtml+xml,application/json,text/plain,*/*";
            try { req.Headers.Add("Accept-Language", "zh-CN,zh;q=0.9"); }
            catch { }
            try { req.Headers.Add("Cache-Control", "no-cache"); }
            catch { }
            try { req.Headers.Add("Pragma", "no-cache"); }
            catch { }
            try { if (!string.IsNullOrEmpty(referer)) req.Referer = referer; }
            catch { }
            try { req.CachePolicy = new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore); }
            catch { }
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.KeepAlive = false;
            req.AllowAutoRedirect = true;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream s = resp.GetResponseStream())
            using (StreamReader r = new StreamReader(s, Encoding.UTF8))
            {
                return r.ReadToEnd();
            }
        }
    }

    /// <summary>鼠标悬停“战斗力”列时弹出的本场对局数据卡片。</summary>
    public sealed class PlayerTipForm : Form
    {
        private static readonly string[] Labels = new string[]
        {
            "经验值", "射击", "击穿", "造成伤害", "被击中", "受到的潜在伤害", "装甲抵消伤害",
            "发现敌人", "击伤敌方战车", "击毁敌方战车", "协助盟友造成伤害",
            "占领敌方基地点数", "保卫基地防御点数", "行驶里程（米）"
        };

        private readonly PlayerEntry _player;
        private readonly int _pad;
        private readonly int _headH;
        private readonly int _rowH;

        public PlayerTipForm(PlayerEntry p)
        {
            _player = p;
            SuspendLayout();
            Text = "对局数据";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            BackColor = Theme.CardBg;
            DoubleBuffered = true;
            _pad = Theme.S(14);
            _headH = Theme.S(78);
            _rowH = Theme.S(24);
            ClientSize = new Size(Theme.S(392), _pad * 2 + _headH + Theme.S(14) + Labels.Length * _rowH + Theme.S(6));
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            ResumeLayout(false);
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                return cp;
            }
        }

        public void PositionAt(Point screen)
        {
            Rectangle wa = Screen.FromPoint(screen).WorkingArea;
            int x = screen.X;
            int y = screen.Y;
            if (x + Width > wa.Right) x = wa.Right - Width - Theme.S(4);
            if (y + Height > wa.Bottom) y = wa.Bottom - Height - Theme.S(4);
            if (x < wa.Left) x = wa.Left;
            if (y < wa.Top) y = wa.Top;
            Location = new Point(x, y);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle card = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRounded(g, card, Theme.S(10), Theme.CardBg);
            Theme.DrawRounded(g, card, Theme.S(10), Theme.CardBorder, 1);

            int pad = _pad;
            string tank = _player.Tank == null ? "" : _player.Tank;
            int tx = pad;
            int tw = Width - pad * 2;
            Theme.DrawText(g, _player.Name, Theme.Cached(11f, FontStyle.Bold), Theme.TextPrimary,
                new Rectangle(tx, pad + Theme.S(2), tw, Theme.S(24)), Theme.LeftFlags);
            Theme.DrawText(g, string.IsNullOrEmpty(tank) ? "—" : tank, Theme.Cached(8.5f), Theme.TextSecondary,
                new Rectangle(tx, pad + Theme.S(27), tw, Theme.S(18)), Theme.LeftFlags);

            BattleStats st = _player.Stats;
            string status;
            Color statusColor;
            if (st == null) { status = "无对局数据"; statusColor = Theme.TextMuted; }
            else if (st.IsAlive) { status = "存活"; statusColor = Theme.Friendly; }
            else { status = "被击毁"; statusColor = Theme.DangerText; }
            Theme.DrawText(g, status, Theme.Cached(9f, FontStyle.Bold), statusColor,
                new Rectangle(tx, pad + Theme.S(47), tw, Theme.S(18)), Theme.LeftFlags);
            string powerText = st == null ? "本局战斗力 —" : ("本局战斗力 " + st.Power);
            Theme.DrawText(g, powerText, Theme.Cached(8.5f), Theme.TextMuted,
                new Rectangle(tx, pad + Theme.S(47), tw, Theme.S(18)), Theme.RightFlags);

            int sepY = pad + _headH;
            using (Pen pen = new Pen(Theme.CardBorder)) g.DrawLine(pen, pad, sepY, Width - pad, sepY);
            int y = sepY + Theme.S(10);

            if (st == null)
            {
                Theme.DrawText(g, "该回放没有战斗结果（未打完），无法显示对局数据。", Theme.Cached(8.5f), Theme.TextMuted,
                    new Rectangle(pad, y, Width - pad * 2, Theme.S(44)), Theme.LeftFlags);
                return;
            }

            for (int i = 0; i < Labels.Length; i++)
            {
                Theme.DrawText(g, Labels[i], Theme.Cached(8.5f), Theme.TextMuted,
                    new Rectangle(pad, y, Width - pad * 2, _rowH), Theme.LeftFlags);
                Theme.DrawText(g, StatValue(st, i), Theme.Cached(9f, FontStyle.Bold), Theme.TextPrimary,
                    new Rectangle(pad, y, Width - pad * 2, _rowH), Theme.RightFlags);
                y += _rowH;
            }
        }

        private static string StatValue(BattleStats st, int i)
        {
            switch (i)
            {
                case 0: return st.Xp.ToString("N0", CultureInfo.InvariantCulture);
                case 1: return st.Shots.ToString(CultureInfo.InvariantCulture);
                case 2: return st.Piercings.ToString(CultureInfo.InvariantCulture);
                case 3: return st.DamageDealt.ToString("N0", CultureInfo.InvariantCulture);
                case 4: return st.HitsReceived.ToString(CultureInfo.InvariantCulture);
                case 5: return st.PotentialDamage.ToString("N0", CultureInfo.InvariantCulture);
                case 6: return st.BlockedDamage.ToString("N0", CultureInfo.InvariantCulture);
                case 7: return st.Spotted.ToString(CultureInfo.InvariantCulture);
                case 8: return st.DamagedVehicles.ToString(CultureInfo.InvariantCulture);
                case 9: return st.Kills.ToString(CultureInfo.InvariantCulture);
                case 10: return st.AssistedDamage.ToString("N0", CultureInfo.InvariantCulture);
                case 11: return st.CapturePoints.ToString(CultureInfo.InvariantCulture);
                case 12: return st.DefensePoints.ToString(CultureInfo.InvariantCulture);
                default: return st.Mileage.ToString("N0", CultureInfo.InvariantCulture) + " 米";
            }
        }
    }

    /// <summary>录制账号统计（“我的账号”用）。</summary>
    public sealed class RecStats
    {
        public string Name = "";
        public string Clan = "";
        public string Tank = "";
        public string AccountId = "";
        public int Count;
        public int Wins;
    }

    /// <summary>检测到多个录制账号时的选择框。</summary>
    public sealed class AccountChooserForm : Form
    {
        public RecStats Selected;

        public AccountChooserForm(List<RecStats> recs)
        {
            SuspendLayout();
            Text = "选择账号";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.WindowBg;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = Theme.Cached(9.5f);
            int shown = Math.Min(recs.Count, 8);
            ClientSize = new Size(Theme.S(460), Theme.S(96 + shown * 44 + 56));

            Label lbl = new Label();
            lbl.Text = "检测到多个录制账号，请选择要查看的账号：";
            lbl.AutoSize = false;
            lbl.Location = new Point(Theme.S(20), Theme.S(16));
            lbl.Size = new Size(Theme.S(420), Theme.S(24));
            lbl.ForeColor = Theme.TextSecondary;
            lbl.Font = Theme.Cached(9f);
            Controls.Add(lbl);

            int y = Theme.S(48);
            for (int i = 0; i < shown; i++)
            {
                RecStats r = recs[i];
                FlatButton btn = new FlatButton();
                btn.Text = string.Format("{0}（{1} 场）", r.Name, r.Count);
                btn.Bounds = new Rectangle(Theme.S(20), y, Theme.S(420), Theme.S(36));
                btn.ShowBorder = true;
                RecStats captured = r;
                btn.Click += delegate { Selected = captured; DialogResult = DialogResult.OK; Close(); };
                Controls.Add(btn);
                y += Theme.S(44);
            }

            FlatButton cancel = new FlatButton();
            cancel.Text = "取消";
            cancel.Bounds = new Rectangle(Theme.S(360), ClientSize.Height - Theme.S(46), Theme.S(80), Theme.S(32));
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(cancel);
            Shown += delegate { Native.DarkTitleBar(this); Program.EnableEscClose(this); };
            ResumeLayout(false);
        }
    }

    /// <summary>NGA 盒子效率（测试）：汇总自己账号在所有回放里的单场盒效率与总胜率。</summary>
    public sealed class BoxPreviewForm : Form
    {
        private readonly List<BattleRecord> _all;
        private Label _title;
        private Label _sub;
        private Label _bigScore;
        private Label _bigScoreSub;
        private Label _status;
        private Label _winRate;
        private Label _countText;
        private readonly List<KeyValuePair<string, Label>> _breakdown = new List<KeyValuePair<string, Label>>();
        private StatCard[] _cards;
        private FlatButton _btnUpdate;
        private readonly Dictionary<string, string> _tankResolved = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _tankTier = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public BoxPreviewForm(List<BattleRecord> all)
        {
            _all = all == null ? new List<BattleRecord>() : all;
            SuspendLayout();
            Text = "NGA盒子效率（测试）";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.WindowBg;
            ClientSize = new Size(Theme.S(1200), Theme.S(760));
            MinimumSize = new Size(Theme.S(1000), Theme.S(640));
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = Theme.Cached(9.5f);

            _title = new Label();
            _title.Text = "NGA盒子效率（测试）";
            _title.Font = Theme.Cached(15f, FontStyle.Bold);
            _title.ForeColor = Theme.TextPrimary;
            _title.AutoSize = false;

            _sub = new Label();
            _sub.AutoSize = false;
            _sub.Font = Theme.Cached(8.5f);
            _sub.ForeColor = Theme.TextSecondary;

            CardPanel hero = new CardPanel();
            hero.Bounds = new Rectangle(Theme.S(20), Theme.S(92), Theme.S(360), Theme.S(250));
            _bigScore = new Label();
            _bigScore.Text = "—";
            _bigScore.Font = Theme.Cached(34f, FontStyle.Bold);
            _bigScore.ForeColor = Theme.Accent;
            _bigScore.TextAlign = ContentAlignment.MiddleLeft;
            _bigScore.AutoSize = false;
            _bigScore.Bounds = new Rectangle(Theme.S(20), Theme.S(60), Theme.S(320), Theme.S(60));
            Label bigCap = new Label();
            bigCap.Text = "平均单场盒效率 S";
            bigCap.Font = Theme.Cached(9f);
            bigCap.ForeColor = Theme.TextMuted;
            bigCap.AutoSize = false;
            bigCap.Bounds = new Rectangle(Theme.S(22), Theme.S(30), Theme.S(300), Theme.S(22));
            _bigScoreSub = new Label();
            _bigScoreSub.AutoSize = false;
            _bigScoreSub.Font = Theme.Cached(9f);
            _bigScoreSub.ForeColor = Theme.TextSecondary;
            _bigScoreSub.Bounds = new Rectangle(Theme.S(22), Theme.S(136), Theme.S(320), Theme.S(70));
            hero.Controls.Add(bigCap);
            hero.Controls.Add(_bigScore);
            hero.Controls.Add(_bigScoreSub);

            CardPanel breakdownCard = new CardPanel();
            breakdownCard.Bounds = new Rectangle(Theme.S(396), Theme.S(92), Theme.S(784), Theme.S(250));
            Label bh = new Label();
            bh.Text = "平均分项拆解";
            bh.Font = Theme.Cached(10f, FontStyle.Bold);
            bh.ForeColor = Theme.TextPrimary;
            bh.AutoSize = false;
            bh.Bounds = new Rectangle(Theme.S(18), Theme.S(14), Theme.S(300), Theme.S(22));
            breakdownCard.Controls.Add(bh);
            string[] bnames = new string[] { "伤害分（直接+协助折算）", "发现分", "承伤分", "基础表现分 B", "占防倍率 ×", "封顶触发比例" };
            for (int i = 0; i < bnames.Length; i++)
            {
                Label bl = new Label();
                bl.Text = bnames[i];
                bl.Font = Theme.Cached(8.5f);
                bl.ForeColor = Theme.TextMuted;
                bl.AutoSize = false;
                bl.Bounds = new Rectangle(Theme.S(18), Theme.S(44 + i * 32), Theme.S(320), Theme.S(24));
                Label bv = new Label();
                bv.Text = "—";
                bv.Font = Theme.Cached(9f, FontStyle.Bold);
                bv.ForeColor = Theme.TextPrimary;
                bv.TextAlign = ContentAlignment.MiddleRight;
                bv.AutoSize = false;
                bv.Bounds = new Rectangle(Theme.S(560), Theme.S(44 + i * 32), Theme.S(200), Theme.S(24));
                breakdownCard.Controls.Add(bl);
                breakdownCard.Controls.Add(bv);
                _breakdown.Add(new KeyValuePair<string, Label>(bnames[i], bv));
            }

            _cards = new StatCard[4];
            string[] ct = new string[] { "总场次", "总胜率", "最高单场", "最低单场" };
            for (int i = 0; i < 4; i++)
            {
                _cards[i] = new StatCard();
                _cards[i].Title = ct[i];
                if (i == 1) _cards[i].ValueColor = Theme.Friendly;
                Controls.Add(_cards[i]);
            }
            _winRate = new Label();
            _winRate.AutoSize = false;
            _winRate.Font = Theme.Cached(9f);
            _winRate.ForeColor = Theme.TextSecondary;
            _countText = new Label();
            _countText.AutoSize = false;
            _countText.Font = Theme.Cached(8.5f);
            _countText.ForeColor = Theme.TextMuted;

            _status = new Label();
            _status.AutoSize = false;
            _status.Font = Theme.Cached(8.5f);
            _status.ForeColor = Theme.TextMuted;

            _btnUpdate = new FlatButton();
            _btnUpdate.Text = "更新车辆资料（联网）";
            _btnUpdate.Size = new Size(Theme.S(180), Theme.S(34));
            _btnUpdate.Click += delegate { StartAggregate(true); };

            FlatButton btnClose = new FlatButton();
            btnClose.Primary = true;
            btnClose.Text = "关闭";
            btnClose.Size = new Size(Theme.S(90), Theme.S(34));
            btnClose.Click += delegate { Close(); };

            Controls.Add(_title);
            Controls.Add(_sub);
            Controls.Add(hero);
            Controls.Add(breakdownCard);
            Controls.Add(_winRate);
            Controls.Add(_countText);
            Controls.Add(_status);
            Controls.Add(btnClose);
            Controls.Add(_btnUpdate);

            Resize += delegate { LayoutUi(btnClose); };
            LayoutUi(btnClose);
            Shown += delegate
            {
                Native.DarkTitleBar(this);
                Program.EnableEscClose(this);
                StartAggregate(false);
            };
            ResumeLayout(false);
        }

        private void LayoutUi(FlatButton btnClose)
        {
            int pad = Theme.S(20);
            int W = ClientSize.Width;
            int H = ClientSize.Height;
            _title.Bounds = new Rectangle(pad, Theme.S(14), Theme.S(500), Theme.S(32));
            _sub.Bounds = new Rectangle(pad + Theme.S(2), Theme.S(50), W - pad * 2, Theme.S(22));
            int cardY = Theme.S(92);
            CardPanel hero = null, bc = null;
            foreach (Control c in Controls)
            {
                CardPanel cp = c as CardPanel;
                if (cp == null) continue;
                if (hero == null) hero = cp; else if (bc == null) bc = cp;
            }
            if (hero != null) hero.Bounds = new Rectangle(pad, cardY, Theme.S(360), Theme.S(250));
            if (bc != null) bc.Bounds = new Rectangle(pad + Theme.S(376), cardY, W - pad * 2 - Theme.S(376), Theme.S(250));
            int statY = cardY + Theme.S(266);
            int gap = Theme.S(10);
            int cw = (W - pad * 2 - gap * 3) / 4;
            for (int i = 0; i < _cards.Length; i++) _cards[i].Bounds = new Rectangle(pad + i * (cw + gap), statY, cw, Theme.S(84));
            int infoY = statY + Theme.S(96);
            _winRate.Bounds = new Rectangle(pad, infoY, W - pad * 2, Theme.S(22));
            _countText.Bounds = new Rectangle(pad, infoY + Theme.S(24), W - pad * 2, Theme.S(20));
            _status.Bounds = new Rectangle(pad, infoY + Theme.S(48), W - pad * 2, Theme.S(36));
            btnClose.Location = new Point(W - pad - btnClose.Width, H - pad - btnClose.Height);
            if (_btnUpdate != null) _btnUpdate.Location = new Point(btnClose.Left - Theme.S(14) - _btnUpdate.Width, H - pad - btnClose.Height);
        }

        private void StartAggregate(bool allowNetwork)
        {
            List<BattleRecord> mine = new List<BattleRecord>();
            string myName = "";
            foreach (BattleRecord b in _all)
            {
                if (b == null || b.Players == null) continue;
                foreach (PlayerEntry p in b.Players)
                {
                    if (p == null) continue;
                    if (p.IsSelf || (!string.IsNullOrEmpty(b.RecorderName) && string.Equals(p.Name, b.RecorderName, StringComparison.OrdinalIgnoreCase)))
                    {
                        mine.Add(b);
                        if (string.IsNullOrEmpty(myName)) myName = p.Name;
                        break;
                    }
                }
            }
            _sub.Text = "账号：" + (string.IsNullOrEmpty(myName) ? "未识别" : myName)
                + " · 本机回放中属于你的场次：" + mine.Count + "（公式：NGA 盒子效率 v2）";
            _status.Text = "正在汇总…（首次会逐辆查询车辆等级/车型并缓存，之后不再联网）";
            if (mine.Count == 0)
            {
                _bigScore.Text = "—";
                _bigScoreSub.Text = "没有识别到你的战斗记录";
                return;
            }

            Thread th = new Thread(delegate()
            {
                int total = mine.Count;
                int wins = 0, counted = 0, capped = 0, failedTank = 0;
                double sumScore = 0, sumDamage = 0, sumSpot = 0, sumRes = 0, sumBase = 0, sumMult = 0, sumU = 0;
                double maxScore = double.MinValue, minScore = double.MaxValue;
                int done = 0;
                foreach (BattleRecord b in mine)
                {
                    done++;
                    PlayerEntry self = null;
                    foreach (PlayerEntry p in b.Players)
                    {
                        if (p != null && (p.IsSelf || string.Equals(p.Name, b.RecorderName, StringComparison.OrdinalIgnoreCase))) { self = p; break; }
                    }
                    if (self == null || self.Stats == null) continue;
                    if (b.Result == "胜利") wins++;
                    string tankRaw = self.TankRaw == null ? "" : self.TankRaw;
                    int tier = 0;
                    string cls = "";
                    bool okTank = false;
                    if (!string.IsNullOrEmpty(tankRaw))
                    {
                        okTank = VehicleInfoService.TryGetCached(tankRaw, out tier, out cls);
                        if (!okTank && allowNetwork)
                        {
                            string msg;
                            okTank = VehicleInfoService.Resolve(tankRaw, self.Stats.TypeCompDescr, out tier, out cls, out msg);
                        }
                    }
                    if (!okTank) { failedTank++; continue; }
                    BoxPowerResult res = BoxPower.Calculate(tier, cls, b.Result == "胜利", self.Stats);
                    if (!res.Ok) continue;
                    if (b.Result == "胜利") { }
                    counted++;
                    sumScore += res.Score;
                    sumDamage += res.DamageScore;
                    sumSpot += res.SpotScore;
                    sumRes += res.ResistanceScore;
                    sumBase += res.BaseScore;
                    sumMult += res.Multiplier;
                    sumU += res.Unclamped;
                    if (res.Capped) capped++;
                    if (res.Score > maxScore) maxScore = res.Score;
                    if (res.Score < minScore) minScore = res.Score;
                    if (done % 3 == 0 || done == total)
                    {
                        try
                        {
                            int dcap = done, tcap = total;
                            BeginInvoke((MethodInvoker)delegate
                            {
                                if (IsDisposed) return;
                                _status.Text = "正在汇总… " + dcap + "/" + tcap + "（已计入 " + counted + "）";
                            });
                        }
                        catch { }
                    }
                }
                double winRate = total > 0 ? wins * 100.0 / total : 0;
                double avg = counted > 0 ? sumScore / counted : 0;
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        if (IsDisposed) return;
                        _bigScore.Text = counted > 0 ? Math.Round(avg, 2).ToString("0.##") : "—";
                        _bigScoreSub.Text = "计入 " + counted + " / " + total + " 场 · 胜 " + wins + " 负 " + (total - wins)
                            + "\r\n未识别车辆 " + failedTank + " 场";
                        _cards[0].Value = total.ToString("N0");
                        _cards[1].Value = winRate.ToString("0.0") + "%";
                        _cards[2].Value = counted > 0 ? maxScore.ToString("0.##") : "—";
                        _cards[3].Value = counted > 0 ? minScore.ToString("0.##") : "—";
                        if (counted > 0)
                        {
                            SetBreakdown(0, (sumDamage / counted).ToString("0.##"));
                            SetBreakdown(1, (sumSpot / counted).ToString("0.##"));
                            SetBreakdown(2, (sumRes / counted).ToString("0.##"));
                            SetBreakdown(3, (sumBase / counted).ToString("0.##"));
                            SetBreakdown(4, "×" + (sumMult / counted).ToString("0.####"));
                            SetBreakdown(5, (capped * 100.0 / counted).ToString("0.0") + "%");
                        }
                        _winRate.Text = "总胜率 " + winRate.ToString("0.0") + "%（胜 " + wins + " / 总 " + total + " 场）"
                            + " · 平均封顶前总分 " + (counted > 0 ? (sumU / counted).ToString("0.##") : "—");
                        _countText.Text = "车辆信息缓存：" + VehicleInfoService.Count + " 辆（保存在 vehicle_info.tsv，查询过的车不会重复联网）";
                        if (!allowNetwork && failedTank > 0)
                        {
                            _status.Text = "已用本地缓存计算 " + counted + " 场；还有 " + failedTank + " 场车辆资料未缓存，点「更新车辆资料（联网）」补全（不会自动联网）。";
                        }
                        else
                        {
                            _status.Text = counted > 0 ? "汇总完成：共 " + counted + " 场参与计算。" : "没有可计算的场次（车辆信息查询失败或缺少本场数据）";
                        }
                    });
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }

        private void SetBreakdown(int index, string text)
        {
            if (index >= 0 && index < _breakdown.Count) _breakdown[index].Value.Text = text;
        }
    }
    public sealed class AboutForm : Form
    {
        public AboutForm(int banCount, string latestDay, int userCount, string replayDir)
        {
            SuspendLayout();
            Text = "关于 / 使用说明";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.WindowBg;
            ClientSize = new Size(Theme.S(700), Theme.S(580));
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = Theme.Cached(9.5f);

            CardPanel card = new CardPanel();
            card.Bounds = new Rectangle(Theme.S(16), Theme.S(16), Theme.S(668), Theme.S(498));
            DarkTextViewer box = new DarkTextViewer();
            box.Bounds = new Rectangle(Theme.S(18), Theme.S(18), Theme.S(632), Theme.S(462));
            box.ForeColor = Theme.TextSecondary;
            box.Font = Theme.Cached(9f);
            box.Text =
                "WOT战绩查询器  v8.55\r\n"
                + "————————————————————————————\r\n\r\n"
                + "用途\r\n"
                + "  扫描《坦克世界》回放文件，自动找出你参与过的战斗中出现的、\r\n"
                + "  已在官方封号名单里的玩家。不注入游戏、不修改任何游戏文件。\r\n\r\n"
                + "数据来源（重要）\r\n"
                + "  · 本程序索引的所有对局/玩家数据，都来自「本机安装的《坦克世界》录像文件\r\n"
                + "    （.wotreplay）」，程序只读取录像，不修改游戏或录像文件。\r\n"
                + "  · 如果游戏设置里没有开启「保存战斗录像」，本机就不会产生回放文件，\r\n"
                + "    程序也就索引不到任何对局/玩家数据。\r\n"
                + "  · 需要先在游戏设置里开启录像保存、并正常打完对局，再点「重新扫描」。\r\n\r\n"
                + "数据情况\r\n"
                + string.Format("  · 封号库：{0:N0} 个昵称，最新封禁日期 {1}\r\n", banCount, string.IsNullOrEmpty(latestDay) ? "—" : latestDay)
                + string.Format("  · 手动导入的昵称：{0} 个（保存在程序目录 user_bans.tsv）\r\n", userCount)
                + "  · 封号库支持自动更新：启动时会检查官网最新封禁公告并抓取封禁名单，\r\n"
                + "    发现新名单会自动合并；左侧「检查封禁名单更新」可手动触发。\r\n"
                + string.Format("  · 回放目录：{0}\r\n", string.IsNullOrEmpty(replayDir) ? "未选择" : replayDir)
                + "  · 车辆名称取自游戏客户端官方本地化文件（2600+ 辆车）。\r\n\r\n"
                + "使用提示\r\n"
                + "  · 左侧为战斗记录，红色「封号 N」标记表示该场有封号玩家。\r\n"
                + "  · 左侧「封禁名单统计」汇总你遇到过的所有封禁玩家：同场次数/敌友分布/\r\n"
                + "    首次与最近同场/封禁日期与原因，点玩家名可看同场记录。\r\n"
                + "  · 右侧把双方玩家分成「队友 / 对手」两个列表，按表格显示：\r\n"
                + "      昵称 / 账号ID / 封禁原因 / 车辆 / 军团 / 战斗力 / 历史封禁数。\r\n"
                + "    战斗力列是本局战斗力评分（由回放里的伤害/击杀/协助/点亮/\r\n"
                + "    占旗/防守/经验折算，离线计算，不等同于偶游盒子效率）。\r\n"
                + "  · 左侧「我的账号」会自动识别回放录制账号（换电脑/换账号无需配置），\r\n"
                + "    可查看该账号的本机战绩、官方战绩与偶游效率；多账号时可选择。\r\n"
                + "  · 鼠标悬停在「战斗力」列上，会弹出该玩家本场对局数据\r\n"
                + "    （经验/射击/击穿/造成伤害/被击中/潜在伤害/装甲抵消/\r\n"
                + "    发现/击伤/击毁/协助/占领/防御/行驶里程）。\r\n"
                + "  · 双击玩家打开信息卡时，会联网查询官方战绩；偶游效率若被\r\n"
                + "    站点风控拦截（403）会给出提示，诊断信息见 net.log。\r\n"
                + "    封号玩家以红字标出，未封号显示绿色「无违规」。\r\n"
                + "  · 双击任意玩家打开信息卡，程序会自动联网查询并直接显示：\r\n"
                + "      官方战绩（wotgame.cn）：WTR / 胜率 / 场次 / 场均伤害 / 最高伤害 /\r\n"
                + "        最高击杀 / 场均协助 / 场均抵挡 / 最高经验 / 场均经验 等；\r\n"
                + "      偶游效率（wotbox.ouj.com）：战斗力 / 近期胜率 / 标准胜败场 /\r\n"
                + "        命中率 / 出战等级 / 场均杀伤 / 经验 / 击毁 / 发现。\r\n"
                + "  · 查询结果会缓存，可点「刷新数据」重新拉取。\r\n"
                + "  · 底部战斗信息左侧的地图缩略图，取自游戏客户端\r\n"
                + "    res/packages/gui-part*.pkg 里的 gui/maps/icons/map/stats 地图背景图\r\n"
                + "    （已内嵌 60 张地图，取不到时回退为红色方块）。\r\n"
                + "  · 底部按钮可复制本场封号名单或导出 CSV。\r\n\r\n"
                + "免责声明\r\n"
                + "  · 昵称匹配存在极小概率的「改名后昵称被他人复用」误判，\r\n"
                + "    结果仅供参考；重要判断请以官方公告为准。\r\n"
                + "  · 官方战绩/偶游战力数据由第三方页面提供，以对方展示为准。\r\n"
                + "  · 本程序为非官方工具，与 Wargaming / 360 无关。\r\n"
                + "  · 请勿利用本工具骚扰、攻击其他玩家。\r\n\r\n"
                + "遇到问题时\r\n"
                + "  点下方「导出诊断包」，把生成的 ZIP 发给开发者即可；\r\n"
                + "  或手动提供数据目录下的 run.log / net.log / error.log。\r\n";

            card.Controls.Add(box);
            FlatButton btnLogDir = new FlatButton();
            btnLogDir.Text = "打开日志目录";
            btnLogDir.Size = new Size(Theme.S(120), Theme.S(34));
            btnLogDir.Location = new Point(Theme.S(18), Theme.S(526));
            btnLogDir.Click += delegate { Program.OpenLogFolder(); };

            FlatButton btnDiag = new FlatButton();
            btnDiag.Text = "导出诊断包";
            btnDiag.Size = new Size(Theme.S(120), Theme.S(34));
            btnDiag.Location = new Point(Theme.S(150), Theme.S(526));
            btnDiag.Click += delegate
            {
                try
                {
                    string p = Program.ExportDiagnostics();
                    DarkMessageBox.Show(this, "诊断包已生成（请把这个 ZIP 发给开发者）：\\r\\n" + p, "导出诊断包");
                }
                catch (Exception ex) { DarkMessageBox.Show(this, "导出失败：" + ex.Message, "导出诊断包"); }
            };

            FlatButton btnOk = new FlatButton();
            btnOk.Primary = true;
            btnOk.Text = "知道了";
            btnOk.Size = new Size(Theme.S(100), Theme.S(34));
            btnOk.Location = new Point(Theme.S(572), Theme.S(526));
            btnOk.Click += delegate { Close(); };
            Controls.Add(card);
            Controls.Add(btnLogDir);
            Controls.Add(btnDiag);
            Controls.Add(btnOk);
            Shown += delegate { Native.DarkTitleBar(this); Program.EnableEscClose(this); };
            ResumeLayout(false);
        }
    }
}








































































































































































