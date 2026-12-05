"""Small, deterministic display-name normalization; never fuzzy item matching."""

from __future__ import annotations

import re
import unicodedata


def normalized_name(value: str) -> str:
    # Normalize full-width presentation forms and spacing next to Han text.
    # Keep spaces inside Latin names, all words, punctuation and colors.
    value = unicodedata.normalize("NFKC", value).strip()
    value = re.sub(r"(?<=[\u3400-\u9fff])\s+|\s+(?=[\u3400-\u9fff])", "", value)
    return re.sub(r"\s+", " ", value)
