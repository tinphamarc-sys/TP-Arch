using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;

namespace TPArch.Plugin.Infrastructure
{
    /// <summary>Cài đặt <see cref="ICommandSender"/> bằng <see cref="CommandInvoker"/> (SendStringToExecute).</summary>
    internal sealed class AcadCommandSender : ICommandSender
    {
        public void Send(string commandName) => CommandInvoker.Send(commandName);
    }
}
