"""Dynamic HTTP allocation. All offsets are half-open and owned by a single plan."""

from dataclasses import dataclass

MIB = 1024 * 1024
MIN_SPLIT = MIB // 2
DEFAULT_CONNECTIONS = 16
MAX_CONNECTIONS = 32


@dataclass
class Span:
    start: int
    end: int
    index: int = 0
    got: int = 0
    state: str = "wait"
    speed: int = 0
    reserved: int = 0
    retries: int = 0

    @property
    def size(self):
        return self.end - self.start

    @property
    def cursor(self):
        return self.start + self.got

    @property
    def available(self):
        # An in-flight read keeps its original byte interval even if a peer is idle.
        return self.end - self.cursor - self.reserved


class RangePlan:
    """No I/O or worker threads. The caller serializes changes with its own lock."""

    def __init__(self, size, covered, limit, strict=False):
        self.limit = max(1, min(MAX_CONNECTIONS, int(limit)))
        self.parts = []
        self.active = set()
        pos = 0
        for start, end in covered:
            if not pos <= start < end <= size:
                raise ValueError("Invalid cached interval")
            if pos < start:
                self.parts.append(Span(pos, start))
            self.parts.append(Span(start, end, got=end - start, state="done"))
            pos = end
        if pos < size:
            self.parts.append(Span(pos, size))
        self.received = sum(p.got for p in self.parts)
        pending = [p for p in self.parts if p.state == "wait"]
        self.minimum = MIN_SPLIT
        if strict and size < 2 * MIN_SPLIT:
            self.minimum = max(1, size // 2)
        # Divide the largest hole first, preserving every cached byte.
        while pending and len(pending) < self.limit:
            largest = max(pending, key=lambda p: p.available)
            if largest.available < 2 * self.minimum:
                break
            pending.append(self._split(largest))
        self.parts.sort(key=lambda p: p.start)
        for index, part in enumerate(self.parts, 1):
            part.index = index
        self.parallelism = min(self.limit, len(pending))
        self.max_parts = len(self.parts) + 512

    def _split(self, donor):
        mid = donor.end - donor.available // 2
        right = Span(mid, donor.end, len(self.parts) + 1)
        donor.end = mid
        self.parts.append(right)
        return right

    def claim(self, adjacent=None):
        """Prefer a waiting neighbor, then a hole, then half the longest active tail."""
        if len(self.active) >= self.limit:
            return None, None
        donor = None
        pending = [p for p in self.parts if p.state == "wait"]
        if pending:
            pick = max(pending, key=lambda p: (p.start == adjacent, p.available))
        else:
            if len(self.parts) >= self.max_parts:
                return None, None
            donor = max(
                (p for p in self.parts if p.state == "active"),
                key=lambda p: p.available,
                default=None,
            )
            if donor is None or donor.available < 2 * self.minimum:
                return None, None
            pick = self._split(donor)
        pick.state = "active"
        self.active.add(pick.index)
        return pick, donor

    def reserve(self, part, chunk):
        if part.reserved or part.state != "active" or part.available <= 0:
            raise ValueError("Invalid read reservation")
        part.reserved = min(part.available, chunk)
        return part.reserved

    def commit(self, part, n):
        if not 0 < n <= part.reserved:
            raise ValueError("Invalid read length")
        part.reserved = 0
        part.got += n
        self.received += n
        if part.cursor == part.end:
            part.state = "done"
            self.active.remove(part.index)

    def backoff(self, part):
        """Return refused work to the queue and reduce simultaneous requests."""
        self.limit = max(1, self.limit // 2)
        part.reserved = 0
        part.speed = 0
        part.state = "wait"
        self.active.remove(part.index)
