namespace Compacty.Palletization.Host;

public sealed class HostProtocolException : Exception
{
    public string Code { get; }

    public HostProtocolException(string code, string message)
        : base(message)
    {
        Code = code;
    }
}
