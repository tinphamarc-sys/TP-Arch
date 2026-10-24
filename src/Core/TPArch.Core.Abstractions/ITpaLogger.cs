using System;

namespace TPArch.Core.Abstractions
{
    /// <summary>
    /// Ghi log. Module dùng interface này thay vì tham chiếu trực tiếp thư viện log.
    /// File log: %LocalAppData%\TP-Arch\logs\
    /// </summary>
    public interface ITpaLogger
    {
        void Info(string message);

        void Warn(string message);

        void Error(string message, Exception? exception = null);
    }
}
