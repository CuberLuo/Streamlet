using System.Collections.Generic;
using System.Linq;

namespace Streamlet
{
    public class Piece
    {
        public int index;
        public long got, total, speed, start;
        public string state;
    }

    public class Transfer
    {
        public string Key, Method, TrackKey, Reason;
        public int Count, Prefix, Limit;
        public long Size;
        public Dictionary<int, Piece> Rows = new Dictionary<int, Piece>();
        public int Done
        {
            get {
                return Prefix + Rows.Values.Count(x => x.state == "done" && x.index > Prefix);
            }
        }
        public int Active
        {
            get {
                return Rows.Values.Count(x => x.state == "active");
            }
        }
        public Piece At(int i)
        {
            Piece p;
            return Rows.TryGetValue(i, out p) ? p : new Piece { index = i, state = i <= Prefix ? "done" : "wait" };
        }
    }
}
