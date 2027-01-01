"""Retry settings for media transfers. Counts exclude the first attempt."""

DOWNLOAD_RETRIES = 3


def retry_delay(retry):
    return 0.5 * 2 ** (retry - 1)
