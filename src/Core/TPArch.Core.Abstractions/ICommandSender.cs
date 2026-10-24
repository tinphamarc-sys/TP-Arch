namespace TPArch.Core.Abstractions
{
    /// <summary>
    /// Gửi lệnh AutoCAD (vd. "TPA_WALL_DRAW"). ViewModel nhận interface này thay vì gọi AutoCAD trực tiếp,
    /// nhờ vậy ViewModel test được bằng một bản giả (fake) ghi lại lệnh đã gửi.
    /// </summary>
    public interface ICommandSender
    {
        void Send(string commandName);
    }
}
