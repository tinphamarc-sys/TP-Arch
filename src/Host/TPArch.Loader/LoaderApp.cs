using System;
using System.IO;
using Autodesk.AutoCAD.Runtime;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: ExtensionApplication(typeof(TPArch.Loader.LoaderApp))]

namespace TPArch.Loader
{
    /// <summary>
    /// Gói cài nạp DLL này thay cho TPArch.Plugin.dll. Có biến môi trường <see cref="DevVariable"/> (chỉ tiến trình AutoCAD do
    /// tools/thu-song-song.ps1 mở mới có) → nạp bản vừa build ở thư mục đó; không có → nạp bản trong gói cài như trước.
    /// Lý do: AutoCAD đã nạp bản cài thì NETLOAD bản build cùng tên bị bỏ qua (.NET trả lại assembly đã nạp).
    /// Không để exception thoát ra: lỗi ở đây làm AutoCAD không nạp TP-Arch nào cả.
    /// </summary>
    public sealed class LoaderApp : IExtensionApplication
    {
        public const string DevVariable = "TPARCH_DEV_BIN";
        private const string PluginFile = "TPArch.Plugin.dll";

        private static string? _message;

        public void Initialize()
        {
            string own = Path.GetDirectoryName(typeof(LoaderApp).Assembly.Location) ?? ".";
            string target = Path.Combine(own, PluginFile);
            try
            {
                string? dev = Environment.GetEnvironmentVariable(DevVariable);
                if (!string.IsNullOrWhiteSpace(dev))
                {
                    // net48: Path.Combine ném lỗi khi có ký tự lạ (vd. dấu " do set TPARCH_DEV_BIN="…" trong .bat) → bỏ dấu ngoặc, lỗi thì dùng bản cài.
                    string candidate = Path.Combine(dev!.Trim().Trim('"'), PluginFile);
                    if (File.Exists(candidate))
                    {
                        target = candidate;
                        _message = $"\nTP-Arch bản thử: {Path.GetDirectoryName(candidate)}";
                    }
                    else
                    {
                        _message = $"\nTP-Arch: không thấy {candidate} — dùng bản đã cài.";
                    }
                }
            }
            catch (System.Exception ex)
            {
                _message = $"\nTP-Arch: biến {DevVariable} sai ({ex.Message}) — dùng bản đã cài.";
            }

            try
            {
                ExtensionLoader.Load(target);
            }
            catch (System.Exception ex)
            {
                _message = $"\nTP-Arch: không nạp được {target} — {ex.GetBaseException().Message}";
            }

            if (_message != null)
            {
                AcApp.Idle += ShowMessage;
            }
        }

        public void Terminate()
        {
        }

        private static void ShowMessage(object? sender, EventArgs e)
        {
            try
            {
                var editor = AcApp.DocumentManager.MdiActiveDocument?.Editor;
                if (editor is null)
                {
                    return;
                }

                AcApp.Idle -= ShowMessage;
                editor.WriteMessage(_message);
            }
            catch (System.Exception)
            {
                AcApp.Idle -= ShowMessage;
            }
        }
    }
}
