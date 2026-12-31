using System.Web.Script.Serialization;

namespace Streamlet
{
    // A parser is never shared between the UI thread and a worker's output reader.
    internal static class JsonCodec
    {
        internal static JavaScriptSerializer Create()
        {
            return new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024, RecursionLimit = 64 };
        }
    }
}
