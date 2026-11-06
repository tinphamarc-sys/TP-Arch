using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using System.Xml.Linq;
using TPArch.Core.Abstractions;
using TPArch.Core.Updates;
using TPArch.Plugin.Infrastructure;
using TPArch.UI.Mvvm;
using TPArch.UI.State;

namespace TPArch.Plugin.Updates
{
    /// <summary>
    /// Cập nhật tool (ADR-0014, người dùng chốt 02/11): lúc mở AutoCAD hỏi GitHub Releases của repo CÔNG KHAI <see cref="Owner"/>/<see cref="Repo"/> (repo mã nguồn
    /// riêng tư) → có bản mới thì hiện nút ⬆ ở đầu khung palette + một dòng lệnh. Bấm → bảng "có gì mới" → Cập nhật = tải zip, kiểm tra, giải nén vào
    /// %LocalAppData%\TPArch\Update. AutoCAD không gỡ được DLL đang nạp → người dùng tự tắt AutoCAD; lúc AutoCAD đóng, script nhỏ chờ AutoCAD thoát hẳn rồi chép
    /// gói mới vào chỗ gói đang cài; lần mở sau là bản mới. Thiết lập người dùng (%AppData%\TPArch) không bị đụng tới.
    /// Mạng chạy luồng nền (KHÔNG gọi AutoCAD); kết quả đưa về luồng giao diện qua Dispatcher.
    /// </summary>
    public sealed class UpdateService : ObservableObject
    {
        public const string Owner = "tinphamarc-sys";
        public const string Repo = "TP-Arch-releases";

        private const string StagedVersionKey = "update.staged.version";
        private const string StagedSourceKey = "update.staged.source";
        private const string StagedNotesKey = "update.staged.notes";
        private const string InstalledNotesKey = "update.notes";
        private const string InstalledVersionKey = "update.notesVersion";
        private const string NotesSeenKey = "update.notesSeen";

        private static readonly HttpClient Http = CreateClient();

        private readonly TpaHost _host;
        private readonly Dispatcher _dispatcher;
        private UpdateInfo? _available;
        private bool _applyStarted;

        internal UpdateService(TpaHost host)
        {
            _host = host;
            _dispatcher = Dispatcher.CurrentDispatcher;
            ReleaseVersion.TryParse(host.Version, out ReleaseVersion current);
            Current = current;
            IsRelease = string.Equals(ChannelOf(Assembly.GetExecutingAssembly()), "release", StringComparison.OrdinalIgnoreCase) && !current.IsZero;
            BundleRoot = FindBundleRoot(host.PluginDirectory);
            OpenCommand = new RelayCommand(() => host.Commands.Send(TpaCommandNames.Update));
        }

        /// <summary>Nút ⬆ đầu khung / tab Trợ giúp → lệnh TPA_UPDATE.</summary>
        public System.Windows.Input.ICommand OpenCommand { get; }

        public static UpdateService? Instance { get; internal set; }

        public ReleaseVersion Current { get; }

        /// <summary>Bản phát hành (pack-release, kênh "release"); bản build thử nhánh / dev → không tự kiểm tra.</summary>
        public bool IsRelease { get; }

        /// <summary>Thư mục TPArch.bundle đang chạy (chứa PackageContents.xml); null = nạp bằng NETLOAD, không tự cài được.</summary>
        public string? BundleRoot { get; }

        public UpdateInfo? Available
        {
            get => _available;
            private set
            {
                if (SetProperty(ref _available, value))
                {
                    OnPropertyChanged(nameof(HasUpdate));
                    OnPropertyChanged(nameof(ChipTip));
                }
            }
        }

        public bool HasUpdate => _available != null;

        public string ChipTip => _available is null ? string.Empty
            : IsStaged(_available.Version) ? $"Bản {_available.Version} đã tải — tắt hết AutoCAD, đợi 15 giây rồi mở lại"
            : $"Có bản mới {_available.Version} — bấm để xem";

        /// <summary>Bản đã tải xong, chờ AutoCAD đóng để cài.</summary>
        public string StagedVersion => ToolState.GetString(StagedVersionKey);

        public bool IsStaged(ReleaseVersion version) =>
            ReleaseVersion.TryParse(StagedVersion, out ReleaseVersion staged) && staged.CompareTo(version) >= 0
            && Directory.Exists(ToolState.GetString(StagedSourceKey));

        /// <summary>Ghi chú "có gì mới" của bản đang dùng (sau khi cập nhật) — tab Trợ giúp.</summary>
        public string InstalledNotes =>
            ToolState.GetString(InstalledVersionKey) == Current.ToString() ? ToolState.GetString(InstalledNotesKey) : string.Empty;

        /// <summary>Bảng "Có gì mới" chưa xem cho bản đang chạy (hiện MỘT lần sau khi cập nhật — Quy chuẩn UI v2 F2).</summary>
        public bool ShouldShowWhatsNew =>
            ReleaseNotesGate.ShouldShow(ToolState.GetString(InstalledVersionKey), Current, ToolState.GetString(NotesSeenKey), ToolState.GetString(InstalledNotesKey));

        public void MarkWhatsNewSeen() => ToolState.SetString(NotesSeenKey, Current.ToString());

        public static string WorkDirectory =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TPArch", "Update");

        /// <summary>
        /// Lúc rảnh đầu tiên sau khi nạp: báo kết quả lần cài trước; bản phát hành thì hỏi GitHub (luồng nền). Trả về dòng nhắn cho dòng lệnh (rỗng = không có).
        /// </summary>
        public string OnStartup()
        {
            string message = FinishPreviousInstall();
            StartApplier();
            if (IsRelease && BundleRoot != null)
            {
                Task.Run(() => FetchNewerAsync(CancellationToken.None)).ContinueWith(
                    t =>
                    {
                        if (t.Status == TaskStatus.RanToCompletion && t.Result != null)
                        {
                            _dispatcher.BeginInvoke(new Action(() => Announce(t.Result)));
                        }
                        else if (t.Exception != null)
                        {
                            _host.Logger.Warn("Không kiểm tra được bản cập nhật: " + t.Exception.GetBaseException().Message);
                        }
                    },
                    TaskScheduler.Default);
            }

            return message;
        }

        /// <summary>Hỏi GitHub ngay (lệnh TPA_UPDATE). Lỗi mạng → ném lỗi cho lệnh báo.</summary>
        public UpdateInfo? CheckNow(TimeSpan timeout)
        {
            using (var cts = new CancellationTokenSource(timeout))
            {
                UpdateInfo? found = Task.Run(() => FetchNewerAsync(cts.Token)).GetAwaiter().GetResult();
                Available = found;
                return found;
            }
        }

        /// <summary>Tải + kiểm tra + giải nén bản mới (luồng nền). <paramref name="progress"/> 0–1.</summary>
        public async Task StageAsync(UpdateInfo info, IProgress<double> progress, CancellationToken token)
        {
            if (BundleRoot is null)
            {
                throw new InvalidOperationException("TP-Arch không chạy từ gói cài (TPArch.bundle) nên không tự cập nhật được.");
            }

            string work = WorkDirectory;
            Directory.CreateDirectory(work);
            string zip = Path.Combine(work, UpdateRules.AssetName(info.Version));
            string extract = Path.Combine(work, info.Version.ToString());

            using (HttpResponseMessage response = await Http.GetAsync(info.ZipUrl, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                long total = response.Content.Headers.ContentLength ?? info.ZipSize;
                using (Stream source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using (var target = new FileStream(zip, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    var buffer = new byte[81920];
                    long done = 0;
                    int read;
                    while ((read = await source.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false)) > 0)
                    {
                        await target.WriteAsync(buffer, 0, read, token).ConfigureAwait(false);
                        done += read;
                        if (total > 0)
                        {
                            progress.Report(Math.Min(1, (double)done / total));
                        }
                    }
                }
            }

            if (info.ZipSize > 0 && new FileInfo(zip).Length != info.ZipSize)
            {
                throw new InvalidDataException("File tải về không đủ dung lượng — thử lại.");
            }

            if (info.Sha256.Length > 0 && !string.Equals(Sha256(zip), info.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException("File tải về bị hỏng (sai mã kiểm tra) — thử lại.");
            }

            if (Directory.Exists(extract))
            {
                Directory.Delete(extract, true);
            }

            ZipFile.ExtractToDirectory(zip, extract);
            string bundle = Path.Combine(extract, UpdateRules.BundleFolder(info.Version).Replace('/', Path.DirectorySeparatorChar));
            string manifest = Path.Combine(bundle, "PackageContents.xml");
            if (!File.Exists(manifest)
                || !ReleaseVersion.TryParse(XDocument.Load(manifest).Root?.Attribute("AppVersion")?.Value, out ReleaseVersion packed)
                || packed.CompareTo(info.Version) != 0)
            {
                throw new InvalidDataException("Gói tải về không đúng cấu trúc TPArch.bundle.");
            }

            File.Delete(zip);
            ToolState.SetString(StagedSourceKey, bundle);
            ToolState.SetString(StagedNotesKey, info.Notes);
            ToolState.SetString(StagedVersionKey, info.Version.ToString());
            TryDelete(Path.Combine(work, "apply.log"));
            _dispatcher.BeginInvoke(new Action(() =>
            {
                StartApplier();
                OnPropertyChanged(nameof(ChipTip));
            }));
        }

        /// <summary>
        /// Có bản đã tải chờ cài → chạy (một lần mỗi phiên) tiến trình chờ AutoCAD đóng rồi thay gói (Core <see cref="UpdateApplyScript"/>). Gọi ngay khi tải xong và mỗi
        /// lần mở AutoCAD còn bản chờ — KHÔNG đợi Terminate lúc đóng (sửa 02/11: có máy tắt / mở AutoCAD vẫn bản cũ). Tiến trình chờ tạo qua WMI nên không bị đóng theo
        /// AutoCAD; mutex trong script → nhiều lần gọi chỉ một tiến trình chờ. Không truy cập AutoCAD.
        /// </summary>
        public void StartApplier()
        {
            if (_applyStarted || BundleRoot is null || !ReleaseVersion.TryParse(StagedVersion, out ReleaseVersion staged)
                || staged.CompareTo(Current) <= 0)
            {
                return;
            }

            string source = ToolState.GetString(StagedSourceKey);
            if (!File.Exists(Path.Combine(source, "PackageContents.xml")))
            {
                return;
            }

            try
            {
                Directory.CreateDirectory(WorkDirectory);
                string log = Path.Combine(WorkDirectory, "apply.log");
                string powershell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
                if (!File.Exists(powershell))
                {
                    powershell = "powershell.exe";
                }

                string launcher = UpdateApplyScript.Launcher(powershell, UpdateApplyScript.Applier(source, BundleRoot, log));
                var start = new ProcessStartInfo(powershell, "-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand " + UpdateApplyScript.Encode(launcher))
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                Process.Start(start)?.Dispose();
                _applyStarted = true;
                _host.Logger.Info($"Cập nhật: đã chạy tiến trình chờ cài bản {staged} (thay {BundleRoot} khi AutoCAD đóng).");
            }
            catch (Exception ex)
            {
                _host.Logger.Error("Không chạy được tiến trình cài bản cập nhật.", ex);
            }
        }

        private void Announce(UpdateInfo info)
        {
            Available = info;
            PluginApp.WriteToCommandLine(IsStaged(info.Version)
                ? $"\nTP-Arch: bản {info.Version} đã tải — tắt HẾT AutoCAD, đợi 15 giây rồi mở lại để dùng."
                : $"\nTP-Arch: có bản mới {info.Version} — bấm nút mũi tên lên cam trên bảng công cụ (hoặc gõ TPA_UPDATE).");
        }

        /// <summary>Lần mở này sau một lần cài: đã lên bản mới → dọn thư mục tải, nhớ ghi chú; cài lỗi → báo.</summary>
        private string FinishPreviousInstall()
        {
            if (!ReleaseVersion.TryParse(StagedVersion, out ReleaseVersion staged))
            {
                return string.Empty;
            }

            if (Current.CompareTo(staged) >= 0)
            {
                ToolState.SetString(InstalledNotesKey, ToolState.GetString(StagedNotesKey));
                ToolState.SetString(InstalledVersionKey, Current.ToString());
                ToolState.SetString(StagedVersionKey, string.Empty);
                ToolState.SetString(StagedSourceKey, string.Empty);
                ToolState.SetString(StagedNotesKey, string.Empty);
                TryDelete(WorkDirectory);
                return $"\nTP-Arch: đã cập nhật lên bản {Current} — có gì mới xem ở tab Trợ giúp.";
            }

            string log = Path.Combine(WorkDirectory, "apply.log");
            ApplyState state = UpdateApplyScript.ReadLog(File.Exists(log) ? File.ReadAllText(log) : null, out string reason);
            if (state == ApplyState.Failed)
            {
                TryDelete(log);
                return $"\nTP-Arch: chưa cài được bản {staged} ({reason}). Tắt HẾT các cửa sổ AutoCAD rồi mở lại.";
            }

            // Tiến trình cài vẫn đang chờ: lúc tắt vẫn còn acad.exe (cửa sổ AutoCAD khác, hoặc mở lại khi AutoCAD cũ chưa thoát hẳn — người dùng 03/11). Nó cài khi
            // AutoCAD đóng hết lần sau.
            if (state == ApplyState.Waiting)
            {
                return $"\nTP-Arch: bản {staged} đã tải nhưng CHƯA cài — lúc tắt vẫn còn AutoCAD chạy. Tắt HẾT các cửa sổ AutoCAD, đợi khoảng 15 giây rồi mở lại.";
            }

            return string.Empty;
        }

        private async Task<UpdateInfo?> FetchNewerAsync(CancellationToken token)
        {
            string url = $"https://api.github.com/repos/{Owner}/{Repo}/releases/latest";
            using (HttpResponseMessage response = await Http.GetAsync(url, token).ConfigureAwait(false))
            {
                if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                {
                    return null;
                }

                response.EnsureSuccessStatusCode();
                string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                return UpdateRules.FindNewer(json, Current);
            }
        }

        private static HttpClient CreateClient()
        {
#if !NET8_0_OR_GREATER
            System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
#endif
            var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TP-Arch-Updater");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            return client;
        }

        private static string ChannelOf(Assembly assembly) =>
            assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "TpaChannel")?.Value ?? string.Empty;

        /// <summary>…\TPArch.bundle\Contents\&lt;năm&gt;\TPArch.Plugin.dll → …\TPArch.bundle.</summary>
        private static string? FindBundleRoot(string pluginDirectory)
        {
            try
            {
                DirectoryInfo? root = new DirectoryInfo(pluginDirectory).Parent?.Parent;
                return root != null && File.Exists(Path.Combine(root.FullName, "PackageContents.xml")) ? root.FullName : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string Sha256(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                return string.Concat(sha.ComputeHash(stream).Select(b => b.ToString("x2")));
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (Directory.Exists(path))
                {
                    Directory.Delete(path, true);
                }
                else if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
                // File còn bị giữ: lần sau dọn.
            }
        }
    }
}
