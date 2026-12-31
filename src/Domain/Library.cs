using System.Collections.Generic;

namespace Streamlet
{
    public class Library
    {
        public Profile P = new Profile { HttpConnections = NetworkSettings.DefaultHttp };
        public List<Media> Items = new List<Media>();
    }
}
