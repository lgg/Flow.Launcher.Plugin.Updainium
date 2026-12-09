namespace Updainium.Integration;

public sealed class OperationGate
{
    private int busy;
    public bool IsBusy => Volatile.Read(ref busy) != 0;
    public bool TryEnter() => Interlocked.CompareExchange(ref busy, 1, 0) == 0;
    public void Exit() => Volatile.Write(ref busy, 0);
}
