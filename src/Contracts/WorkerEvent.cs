namespace Streamlet
{
    // Keep the JSON field names in sync with the Python worker.
    public class MediaSummary
    {
        public string title, url, author;
        public int duration, height;
    }

    public class WorkerEvent : MediaSummary
    {
        public int count, prefix, limit;
        public long reused;
        public string group, method;
        public Piece[] parts;
        public string kind, text, path, track, phase;
        public long got, total, speed, size;
        public double percent;
        public int eta;
        public int[] heights;
        public MediaSummary[] items;
        public bool more, checking;
    }
}
