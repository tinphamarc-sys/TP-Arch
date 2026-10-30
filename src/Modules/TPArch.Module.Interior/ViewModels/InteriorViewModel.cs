using System;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Interior.ViewModels
{
    /// <summary>Tab "Nội thất" (R4a phòng, R4b đồ): nút đặt phòng / đồ, cập nhật, bảng thống kê, mở thư mục thư viện. Mọi nút chỉ gửi lệnh TPA_* (rule wpf-mvvm).</summary>
    public sealed class InteriorViewModel : ObservableObject
    {
        internal InteriorViewModel(ICommandSender commands)
        {
            if (commands is null)
            {
                throw new ArgumentNullException(nameof(commands));
            }

            PlaceRoomCommand = new RelayCommand(() => commands.Send(InteriorCommandNames.RoomPlace));
            UpdateRoomsCommand = new RelayCommand(() => commands.Send(InteriorCommandNames.RoomUpdate));
            ScheduleCommand = new RelayCommand(() => commands.Send(InteriorCommandNames.RoomSchedule));
            FinishScheduleCommand = new RelayCommand(() => commands.Send(InteriorCommandNames.FinishSchedule));
            PlaceFurnitureCommand = new RelayCommand(() => commands.Send(InteriorCommandNames.FurniturePlace));
            FurnitureScheduleCommand = new RelayCommand(() => commands.Send(InteriorCommandNames.FurnitureSchedule));
            OpenLibraryCommand = new RelayCommand(OpenLibrary);
        }

        public ICommand PlaceRoomCommand { get; }

        public ICommand UpdateRoomsCommand { get; }

        public ICommand ScheduleCommand { get; }

        /// <summary>Bảng hoàn thiện (chặng M9).</summary>
        public ICommand FinishScheduleCommand { get; }

        public ICommand PlaceFurnitureCommand { get; }

        public ICommand FurnitureScheduleCommand { get; }

        /// <summary>Mở thư mục thư viện đồ cá nhân trong Explorer (tạo nếu chưa có).</summary>
        public ICommand OpenLibraryCommand { get; }

        public string LibraryFolder => Services.FurnitureLibrary.Folder;

        private void OpenLibrary()
        {
            try
            {
                System.IO.Directory.CreateDirectory(LibraryFolder);
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "\"" + LibraryFolder + "\"") { UseShellExecute = true });
            }
            catch (Exception)
            {
                // Không mở được Explorer: đường dẫn hiện trên tab để người dùng tự mở.
            }
        }
    }
}
