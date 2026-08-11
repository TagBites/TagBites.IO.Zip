namespace TagBites.IO.Zip.Utils;

internal class ReadWriteLocker
{
    private readonly object _sync = new();
    private int _readerCount;
    private bool _isWriting;


    public void EnterRead()
    {
        lock (_sync)
        {
            while (_isWriting)
                Monitor.Wait(_sync);

            _readerCount++;
        }
    }
    public void ExitRead()
    {
        lock (_sync)
        {
            if (--_readerCount == 0)
                Monitor.PulseAll(_sync);
        }
    }
    public void EnterWrite()
    {
        lock (_sync)
        {
            while (_isWriting || _readerCount > 0)
                Monitor.Wait(_sync);

            _isWriting = true;
        }
    }
    public void ExitWrite()
    {
        lock (_sync)
        {
            _isWriting = false;
            Monitor.PulseAll(_sync);
        }
    }
}
