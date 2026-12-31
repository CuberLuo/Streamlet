using System;

namespace Streamlet
{
    public partial class Shell
    {
        static string Protocol(Transfer t)
        {
            return t.Method == "Range"  ? Locale.Text("protocol.range")
                   : t.Method == "HTTP" ? Locale.Text("protocol.single")
                                        : t.Method;
        }

        static string PieceState(Piece p, string state)
        {
            if (p.state == "done")
                return Locale.Text("status.done");
            if (p.state == "failed")
                return Locale.Text("status.failed");
            if (state == "pause")
                return Locale.Text("status.paused");
            if (state == "cancel")
                return Locale.Text("status.canceled");
            if (state == "fail")
                return Locale.Text("status.incomplete");
            if (p.state == "retry")
                return Locale.Text("status.retrying");
            if (p.state == "active")
                return Locale.Text("status.downloading");
            return Locale.Text("status.waiting");
        }

        static double Fraction(Piece p)
        {
            return p.state == "done" ? 1 : p.total <= 0 ? 0 : Math.Max(0, Math.Min(1, p.got / (double)p.total));
        }

        static string FractionLabel(Piece p)
        {
            return p.state == "done" ? "100%"
                   : p.total > 0     ? (Fraction(p) * 100).ToString("0.0") + "%"
                   : p.got > 0       ? "—"
                                     : "0%";
        }

        static string PieceColor(Piece p)
        {
            return p.state == "done" ? Green : p.state == "failed" ? Red : p.state == "active" ? Blue : Muted;
        }

        static string Volume(Piece p)
        {
            if (p.total > 0)
                return Bytes(p.got) + " / " + Bytes(p.total);
            if (p.got > 0)
                return Bytes(p.got);
            return "—";
        }
    }
}
