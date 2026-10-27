using System;

namespace TPArch.Module.Project.Services
{
    /// <summary>Bật / tắt "tầng đang vẽ tự theo khung mặt bằng đang xem" — <see cref="LevelViewFollower"/>; ViewModel dùng interface để test được.</summary>
    public interface ILevelFollowOption
    {
        bool FollowView { get; set; }

        event EventHandler? FollowChanged;
    }
}
