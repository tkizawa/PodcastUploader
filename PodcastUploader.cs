using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Playwright;

namespace PodcastUploader
{
    /// <summary>
    /// エピソード設定情報モデル
    /// </summary>
    public class EpisodeInfo
    {
        public int EpisodeNumber { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string AudioFilePath { get; set; } = string.Empty;
    }

    /// <summary>
    /// ウィンドウ位置・サイズ等のアプリケーション設定モデル
    /// </summary>
    public class AppSettings
    {
        public int? WindowLeft { get; set; }
        public int? WindowTop { get; set; }
        public int WindowWidth { get; set; } = 650;
        public int WindowHeight { get; set; } = 460;
        public bool IsMaximized { get; set; } = false;
    }

    /// <summary>
    /// 多言語リソース（日本語・英語）管理クラス
    /// </summary>
    public static class Strings
    {
        public static bool IsJapanese => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ja", StringComparison.OrdinalIgnoreCase);

        public static string AppTitle(string version) => IsJapanese
            ? $"ポッドキャスト自動アップロード (Spotify向け) v{version}"
            : $"Podcast Auto Uploader (for Spotify) v{version}";

        public static string AudioFileLabel => IsJapanese ? "音声ファイル:" : "Audio File:";
        public static string BrowseButton => IsJapanese ? "参照..." : "Browse...";
        public static string UploadButton => IsJapanese ? "アップロード実行" : "Execute Upload";
        public static string FileFilter => IsJapanese ? "音声ファイル|*.mp3;*.wav;*.m4a;*.ogg|すべてのファイル|*.*" : "Audio Files|*.mp3;*.wav;*.m4a;*.ogg|All Files|*.*";
        public static string AudioFileNotFound => IsJapanese ? "音声ファイルが見つかりません。" : "Audio file not found.";
        public static string ErrorTitle => IsJapanese ? "エラー" : "Error";
        public static string CompleteTitle => IsJapanese ? "完了" : "Complete";
        public static string ConfigLoadFailed => IsJapanese ? "設定ファイルの読み込みに失敗しました: " : "Failed to load configuration file: ";
        public static string ConfigSaveFailed => IsJapanese ? "設定の保存に失敗しました: " : "Failed to save configuration: ";
        public static string TagAnalyzing => IsJapanese ? "MP3ファイルのタグ情報を解析中..." : "Analyzing MP3 tag information...";
        public static string TitleEmptyError => IsJapanese ? "MP3ファイルのタイトル(タグ)が空、または設定されていません。" : "MP3 title tag is empty or not set.";
        public static string EpisodeNumberNotFound(string title) => IsJapanese
            ? $"MP3のタイトルに「第〇〇回」が含まれていません。\n読み取ったタイトル: {title}"
            : $"The title does not contain episode pattern like '第〇〇回'.\nRead title: {title}";
        public static string PlaywrightInitializing => IsJapanese ? "Playwrightを初期化中..." : "Initializing Playwright...";
        public static string BrowserLaunching => IsJapanese ? "ブラウザを起動しています..." : "Launching browser...";
        public static string OpeningSpotify => IsJapanese ? "Spotify Creatorsのページを開いています..." : "Opening Spotify Creators page...";
        public static string StartingUploadProcess => IsJapanese ? "自動アップロード処理を開始します..." : "Starting automated upload process...";
        public static string ClickingNewEpisode => IsJapanese ? "「新しいエピソード」または「Create」ボタンをクリックします..." : "Clicking 'New Episode' or 'Create' button...";
        public static string UploadingFile(string filename) => IsJapanese ? $"{filename} をアップロードします..." : $"Uploading {filename}...";
        public static string WaitingUploadScreen => IsJapanese ? "アップロード画面の遷移を待機中..." : "Waiting for upload screen transition...";
        public static string EnteringTitle => IsJapanese ? "タイトルを入力します..." : "Entering title...";
        public static string EnablingHtmlMode => IsJapanese ? "説明文のHTML入力モードを有効にします..." : "Enabling HTML mode for description...";
        public static string EnteringDescription => IsJapanese ? "説明文を入力します..." : "Entering description...";
        public static string SettingSeasonEpisode => IsJapanese ? "シーズン番号とエピソード番号を設定します..." : "Setting season and episode numbers...";
        public static string ProceedingToPublishSettings => IsJapanese ? "「次へ」ボタンをクリックして公開設定画面へ進みます..." : "Clicking 'Next' to proceed to publish settings...";
        public static string SelectingPublishNow => IsJapanese ? "公開日「今すぐ」を選択します..." : "Selecting 'Publish Now' date...";
        public static string AutoInputCompleted => IsJapanese ? "★すべての自動入力処理が完了しました！" : "★ All automated input tasks completed!";
        public static string ManualCheckNotice => IsJapanese
            ? "ブラウザで入力内容やファイルのアップロード状況を確認し、問題なければ手動で「公開」等のボタンを押して完了させてください。"
            : "Please review the entered content and upload status in the browser, and click 'Publish' manually.";
        public static string AutoCloseNotice => IsJapanese
            ? "30秒後にブラウザは自動的に閉じられますが、その前に手動で完了させてください。"
            : "The browser will close automatically in 30 seconds, please complete manually before then.";
        public static string CompleteDialogMessage => IsJapanese
            ? "自動アップロード処理が完了しました。\n手動で確認を行い、「公開」ボタンを押してください。"
            : "Automated upload completed.\nPlease check the browser and click 'Publish' manually.";
        public static string ProcessCompleted => IsJapanese ? "処理が完了しました。" : "Process completed.";
    }

    /// <summary>
    /// メイン画面
    /// </summary>
    public class MainForm : Form
    {
        private TextBox txtFilePath = null!;
        private Button btnBrowse = null!;
        private Button btnUpload = null!;
        private TextBox txtLog = null!;

        // JSONシリアライズ設定（UnicodeエスケープせずUTF-8で保存）
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        public MainForm()
        {
            InitializeComponent();
            RestoreWindowState();
            LoadConfig();

            this.FormClosing += MainForm_FormClosing;
        }

        /// <summary>
        /// アプリケーションデータディレクトリ（AppData\Local\PodcastUploader）の取得
        /// </summary>
        private static string GetAppDataDir()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string dir = Path.Combine(appData, "PodcastUploader");
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
            return dir;
        }

        /// <summary>
        /// episode.json の保存先パスを取得（初回は既存ファイルからコピー）
        /// </summary>
        private string GetConfigPath()
        {
            string targetPath = Path.Combine(GetAppDataDir(), "episode.json");

            // AppData\Local\PodcastUploader\episode.json がまだ存在しない場合、
            // 開発フォルダまたはアプリ同梱の episode.json を初期テンプレートとしてコピー
            if (!File.Exists(targetPath))
            {
                string? initialSource = FindInitialConfigFile();
                if (initialSource != null && File.Exists(initialSource))
                {
                    try
                    {
                        File.Copy(initialSource, targetPath, overwrite: false);
                    }
                    catch { }
                }
            }

            return targetPath;
        }

        /// <summary>
        /// 初回テンプレート用の episode.json を探索
        /// </summary>
        private static string? FindInitialConfigFile()
        {
            // 1. プロジェクトディレクトリの検索
            var currentDirectory = new DirectoryInfo(AppContext.BaseDirectory);
            while (currentDirectory != null)
            {
                var projectFilePath = Path.Combine(currentDirectory.FullName, "PodcastUploader.csproj");
                if (File.Exists(projectFilePath))
                {
                    string candidate = Path.Combine(currentDirectory.FullName, "episode.json");
                    if (File.Exists(candidate)) return candidate;
                }
                currentDirectory = currentDirectory.Parent;
            }

            // 2. アプリ実行パス直下
            string baseDirCandidate = Path.Combine(AppContext.BaseDirectory, "episode.json");
            if (File.Exists(baseDirCandidate)) return baseDirCandidate;

            return null;
        }

        /// <summary>
        /// settings.json（ウィンドウ位置など）のパスを取得
        /// </summary>
        private static string GetSettingsPath()
        {
            return Path.Combine(GetAppDataDir(), "settings.json");
        }

        /// <summary>
        /// UIコントロールの初期化
        /// </summary>
        private void InitializeComponent()
        {
            string version = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "1.0.0.0";
            this.Text = Strings.AppTitle(version);
            this.ClientSize = new Size(650, 420);
            this.MinimumSize = new Size(650, 460);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.DoubleBuffered = true;
            this.ResizeRedraw = true;

            // アプリケーションアイコンの設定
            try
            {
                var exePath = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                {
                    this.Icon = Icon.ExtractAssociatedIcon(exePath);
                }
            }
            catch { }

            Label lblFile = new Label() { Text = Strings.AudioFileLabel, Left = 10, Top = 15, AutoSize = true };
            txtFilePath = new TextBox() { Left = 110, Top = 12, Width = 430, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            btnBrowse = new Button() { Text = Strings.BrowseButton, Left = 550, Top = 10, Width = 90, Height = 28, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            btnUpload = new Button() { Text = Strings.UploadButton, Left = 10, Top = 50, Width = 630, Height = 40, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            txtLog = new TextBox() { Left = 10, Top = 100, Width = 630, Height = 300, Multiline = true, ScrollBars = ScrollBars.Vertical, ReadOnly = true, Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };

            btnBrowse.Click += BtnBrowse_Click;
            btnUpload.Click += async (s, e) => await BtnUpload_Click(s, e);

            this.Controls.Add(lblFile);
            this.Controls.Add(txtFilePath);
            this.Controls.Add(btnBrowse);
            this.Controls.Add(btnUpload);
            this.Controls.Add(txtLog);
        }

        /// <summary>
        /// ウィンドウの位置・サイズを復元
        /// </summary>
        private void RestoreWindowState()
        {
            try
            {
                string settingsPath = GetSettingsPath();
                if (File.Exists(settingsPath))
                {
                    string json = File.ReadAllText(settingsPath);
                    var settings = JsonSerializer.Deserialize<AppSettings>(json);
                    if (settings != null && settings.WindowWidth > 200 && settings.WindowHeight > 200)
                    {
                        if (settings.WindowLeft.HasValue && settings.WindowTop.HasValue)
                        {
                            // マルチモニターの負座標も含め、いずれかのスクリーン領域内に収まるかチェック
                            var targetRect = new Rectangle(settings.WindowLeft.Value, settings.WindowTop.Value, settings.WindowWidth, settings.WindowHeight);
                            bool isVisibleOnAnyScreen = false;
                            foreach (var screen in Screen.AllScreens)
                            {
                                if (screen.WorkingArea.IntersectsWith(targetRect))
                                {
                                    isVisibleOnAnyScreen = true;
                                    break;
                                }
                            }

                            if (isVisibleOnAnyScreen)
                            {
                                this.StartPosition = FormStartPosition.Manual;
                                this.Location = new Point(settings.WindowLeft.Value, settings.WindowTop.Value);
                            }
                        }

                        this.Size = new Size(settings.WindowWidth, settings.WindowHeight);

                        if (settings.IsMaximized)
                        {
                            this.WindowState = FormWindowState.Maximized;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log($"{Strings.ConfigLoadFailed}{ex.Message}");
            }
        }

        /// <summary>
        /// ウィンドウ終了時に位置・サイズを保存
        /// </summary>
        private void MainForm_FormClosing(object? sender, FormClosingEventArgs e)
        {
            try
            {
                var settings = new AppSettings();

                if (this.WindowState == FormWindowState.Normal)
                {
                    settings.WindowLeft = this.Location.X;
                    settings.WindowTop = this.Location.Y;
                    settings.WindowWidth = this.Size.Width;
                    settings.WindowHeight = this.Size.Height;
                    settings.IsMaximized = false;
                }
                else
                {
                    settings.WindowLeft = this.RestoreBounds.Left;
                    settings.WindowTop = this.RestoreBounds.Top;
                    settings.WindowWidth = this.RestoreBounds.Width;
                    settings.WindowHeight = this.RestoreBounds.Height;
                    settings.IsMaximized = (this.WindowState == FormWindowState.Maximized);
                }

                string settingsPath = GetSettingsPath();
                string json = JsonSerializer.Serialize(settings, JsonOptions);
                File.WriteAllText(settingsPath, json);
            }
            catch { }
        }

        /// <summary>
        /// episode.json の設定を読み込み
        /// </summary>
        private void LoadConfig()
        {
            string configPath = GetConfigPath();
            if (File.Exists(configPath))
            {
                try
                {
                    string jsonString = File.ReadAllText(configPath);
                    var episodeInfo = JsonSerializer.Deserialize<EpisodeInfo>(jsonString);
                    if (episodeInfo != null && !string.IsNullOrWhiteSpace(episodeInfo.AudioFilePath))
                    {
                        txtFilePath.Text = episodeInfo.AudioFilePath;
                    }
                }
                catch (Exception ex)
                {
                    Log($"{Strings.ConfigLoadFailed}{ex.Message}");
                }
            }
        }

        private void BtnBrowse_Click(object? sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Filter = Strings.FileFilter;
                if (ofd.ShowDialog() == DialogResult.OK)
                {
                    txtFilePath.Text = ofd.FileName;
                }
            }
        }

        private void Log(string message)
        {
            if (InvokeRequired)
            {
                Invoke(new Action(() => Log(message)));
                return;
            }
            txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}\r\n");
        }

        private async Task BtnUpload_Click(object? sender, EventArgs e)
        {
            string audioFilePath = txtFilePath.Text;
            if (!File.Exists(audioFilePath))
            {
                MessageBox.Show(Strings.AudioFileNotFound, Strings.ErrorTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            string configPath = GetConfigPath();
            EpisodeInfo? episodeInfo = null;
            
            // 設定ファイルが存在すれば読み込み
            if (File.Exists(configPath))
            {
                try
                {
                    string jsonString = await File.ReadAllTextAsync(configPath);
                    episodeInfo = JsonSerializer.Deserialize<EpisodeInfo>(jsonString);
                }
                catch { }
            }

            if (episodeInfo == null)
            {
                episodeInfo = new EpisodeInfo();
            }

            // 更新して AppData\Local\PodcastUploader\episode.json へ UTF-8 保存
            episodeInfo.AudioFilePath = audioFilePath;
            try
            {
                await File.WriteAllTextAsync(configPath, JsonSerializer.Serialize(episodeInfo, JsonOptions));
            }
            catch (Exception ex)
            {
                Log($"{Strings.ConfigSaveFailed}{ex.Message}");
            }

            btnUpload.Enabled = false;
            btnBrowse.Enabled = false;
            txtFilePath.Enabled = false;

            try
            {
                await RunUploadProcess(audioFilePath, episodeInfo);
            }
            catch (Exception ex)
            {
                Log($"{Strings.ErrorTitle}: {ex.Message}");
                MessageBox.Show($"{Strings.ErrorTitle}:\n{ex.Message}", Strings.ErrorTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnUpload.Enabled = true;
                btnBrowse.Enabled = true;
                txtFilePath.Enabled = true;
                Log(Strings.ProcessCompleted);
            }
        }

        /// <summary>
        /// Playwright による Spotify Creators への自動アップロード処理
        /// </summary>
        private async Task RunUploadProcess(string audioFilePath, EpisodeInfo episodeInfo)
        {
            Log(Strings.TagAnalyzing);
            var tfile = TagLib.File.Create(audioFilePath);
            string episodeTitle = tfile.Tag.Title;

            if (string.IsNullOrWhiteSpace(episodeTitle))
            {
                throw new Exception(Strings.TitleEmptyError);
            }

            var match = Regex.Match(episodeTitle, @"第(\d+)回");
            if (!match.Success)
            {
                throw new Exception(Strings.EpisodeNumberNotFound(episodeTitle));
            }

            string episodeNumberStr = match.Groups[1].Value;
            string description = episodeInfo.Description;
            string url = "https://creators.spotify.com/dash/show/22iMko5ns9X5DmwDgW4ut2/home";

            Log(Strings.PlaywrightInitializing);
            using var playwright = await Playwright.CreateAsync();

            // ブラウザユーザーデータ保存先も AppData\Local\PodcastUploader 配下にして書き込み権限問題を防止
            string userDataDir = Path.Combine(GetAppDataDir(), "browser_data");

            Log(Strings.BrowserLaunching);
            await using var context = await playwright.Chromium.LaunchPersistentContextAsync(userDataDir, new BrowserTypeLaunchPersistentContextOptions
            {
                Headless = false,
                SlowMo = 500
            });

            var page = context.Pages.Count > 0 ? context.Pages[0] : await context.NewPageAsync();

            Log(Strings.OpeningSpotify);
            await page.GotoAsync(url);
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

            Log(Strings.StartingUploadProcess);

            if (!File.Exists(audioFilePath))
            {
                await File.WriteAllBytesAsync(audioFilePath, new byte[1024]);
            }

            Log(Strings.ClickingNewEpisode);
            var newEpisodeBtn = page.Locator("span:has-text('新しいエピソード'), span:has-text('New Episode'), span:has-text('Create'), button:has-text('Create'), span:has-text('作成'), button:has-text('作成')").First;
            await newEpisodeBtn.ClickAsync();

            Log(Strings.UploadingFile(Path.GetFileName(audioFilePath)));
            var fileInput = page.Locator("input[type='file']").First;
            await fileInput.SetInputFilesAsync(audioFilePath);

            Log(Strings.WaitingUploadScreen);
            await Task.Delay(3000);

            Log(Strings.EnteringTitle);
            var titleInput = page.GetByRole(AriaRole.Textbox, new() { NameRegex = new Regex("Title|タイトル", RegexOptions.IgnoreCase) }).First;
            await titleInput.FillAsync(episodeTitle);

            Log(Strings.EnablingHtmlMode);
            var htmlToggle = page.Locator("label:has-text('HTML')").First;
            await htmlToggle.ClickAsync();
            await Task.Delay(500);

            Log(Strings.EnteringDescription);
            var descInput = page.Locator("textarea[name='description'], div[role='textbox'][name='description']").First;
            await descInput.ClickAsync();
            await page.Keyboard.PressAsync("Control+A");
            await page.Keyboard.PressAsync("Backspace");

            try
            {
                await descInput.FillAsync(description);
            }
            catch
            {
                await page.Keyboard.InsertTextAsync(description);
            }

            Log(Strings.SettingSeasonEpisode);
            var seasonInput = page.Locator("input[name='podcastSeasonNumber'], input#season-number").First;
            await seasonInput.FillAsync("1");

            var episodeInput = page.Locator("input[name='podcastEpisodeNumber'], input#episode-number").First;
            await episodeInput.FillAsync(episodeNumberStr);

            Log(Strings.ProceedingToPublishSettings);
            var nextBtn = page.Locator("button:has-text('次へ'), button:has-text('Next')").First;
            await nextBtn.ClickAsync();
            await Task.Delay(2000);

            Log(Strings.SelectingPublishNow);
            var publishNowRadio = page.Locator("label[for='publish-date-now']").First;
            await publishNowRadio.ClickAsync();

            Log(Strings.AutoInputCompleted);
            Log(Strings.ManualCheckNotice);
            Log(Strings.AutoCloseNotice);
            await Task.Delay(30000);

            MessageBox.Show(Strings.CompleteDialogMessage, Strings.CompleteTitle, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();
            // Windows のテーマ設定（アプリのモード）に応じてライト／ダークモードを自動切替
#pragma warning disable WFO5001
            Application.SetColorMode(SystemColorMode.System);
#pragma warning restore WFO5001
            Application.Run(new MainForm());
        }
    }
}
