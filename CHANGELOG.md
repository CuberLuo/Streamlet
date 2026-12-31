# Changelog

## 2.3.0

- Added dynamic HTTP range splitting, connection reuse on compatible direct links and concurrency backoff for busy servers.
- Split the old shared setting into HTTP connections (16 by default, up to 32) and HLS/DASH concurrency (8 by default, up to 16). Upgrading from 4 applies the new defaults.
- Slimmed the scrollbar grip to 4 device-independent pixels, expanding to 6 on hover or drag. Kept the larger pointer target.
- Added byte-proportional HTTP progress, live connection counts and compatibility with legacy fixed-block caches.
- Separated queue policy, storage, runtime, worker supervision and HTTP scheduling. Added [architecture notes](docs/ARCHITECTURE.md) and regression tests.

## 2.2.0

- Added Simplified Chinese, Traditional Chinese and English for the interface and worker messages. Simplified Chinese is the default. The selection applies when settings are saved.
- Removed custom application shortcuts, TXT file import and its drag-and-drop handler. Multi-line paste remains available.
- Simplified Help & About to show the author, version, data folder and frequently asked questions. Third-party notices are in the repository.
- Added translated guides, a Windows build workflow, locale checks and regression tests for the desktop interface and transfers.

## 2.1.0

- Added sample checks for resuming an existing HTTP partial file in parallel and an optional strict range mode.
- Added a circular theme transition with a reduced-motion fallback.

## 2.0.0

- Added segment details, dark and light themes, and separate Lite and Full editions.
