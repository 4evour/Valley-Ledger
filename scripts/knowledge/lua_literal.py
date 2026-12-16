"""Read literal Lua data tables, never run Lua code or evaluate expressions.

This intentionally accepts a small data-only subset used by Wiki modules. An
unsupported expression is an error, not an empty table or an invented value.
"""

from __future__ import annotations

import math
import re


class LiteralError(ValueError):
    """Unsupported, ambiguous, oversized, or malformed data input."""


class LuaLiteral:
    def __init__(self, text: str, max_depth: int = 64):
        if len(text) > 5_000_000:
            raise LiteralError("source exceeds 5 million characters")
        self.text = text
        self.pos = 0
        self.max_depth = max_depth
        self.values = 0

    def fail(self, message: str):
        line = len(re.findall(r"\r\n|\r|\n", self.text[: self.pos])) + 1
        raise LiteralError(f"line {line}, offset {self.pos}: {message}")

    def skip(self):
        while self.pos < len(self.text):
            if self.text[self.pos].isspace():
                self.pos += 1
            elif self.text.startswith("--", self.pos):
                self.pos += 2
                match = re.match(r"\[(=*)\[", self.text[self.pos :])
                if match:
                    end = "]" + match[1] + "]"
                    self.pos += len(match[0])
                    at = self.text.find(end, self.pos)
                    if at < 0:
                        self.fail("unterminated block comment")
                    self.pos = at + len(end)
                else:
                    ending = re.search(r"\r\n|\r|\n", self.text[self.pos :])
                    self.pos = (
                        len(self.text) if ending is None else self.pos + ending.end()
                    )
            else:
                return

    def take(self, symbol: str) -> bool:
        self.skip()
        if self.text.startswith(symbol, self.pos):
            self.pos += len(symbol)
            return True
        return False

    def expect(self, symbol: str):
        if not self.take(symbol):
            self.fail(f"expected {symbol!r}")

    def string(self) -> str:
        quote = self.text[self.pos]
        self.pos += 1
        chars = []
        escapes = {
            "a": "\a",
            "b": "\b",
            "f": "\f",
            "n": "\n",
            "r": "\r",
            "t": "\t",
            "v": "\v",
            "\\": "\\",
            '"': '"',
            "'": "'",
        }
        while self.pos < len(self.text):
            c = self.text[self.pos]
            self.pos += 1
            if c == quote:
                return "".join(chars)
            if c in "\r\n":
                self.fail("unescaped newline in string")
            if c != "\\":
                chars.append(c)
                continue
            if self.pos == len(self.text):
                self.fail("unterminated escape")
            c = self.text[self.pos]
            self.pos += 1
            if c in escapes:
                chars.append(escapes[c])
            elif c == "\n":
                chars.append("\n")
            elif c == "\r":
                if self.pos < len(self.text) and self.text[self.pos] == "\n":
                    self.pos += 1
                chars.append("\n")
            elif c == "z":
                while self.pos < len(self.text) and self.text[self.pos].isspace():
                    self.pos += 1
            elif c == "x":
                raw = self.text[self.pos : self.pos + 2]
                if not re.fullmatch(r"[0-9a-fA-F]{2}", raw):
                    self.fail("invalid hexadecimal escape")
                chars.append(chr(int(raw, 16)))
                self.pos += 2
            elif c.isascii() and c.isdigit():
                raw = c
                while (
                    len(raw) < 3
                    and self.pos < len(self.text)
                    and self.text[self.pos] in "0123456789"
                ):
                    raw += self.text[self.pos]
                    self.pos += 1
                if int(raw) > 255:
                    self.fail("decimal escape exceeds byte range")
                chars.append(chr(int(raw)))
            else:
                self.fail("unsupported string escape")
        self.fail("unterminated string")

    def value(self, depth: int = 0):
        if depth > self.max_depth:
            self.fail("table nesting limit exceeded")
        self.values += 1
        if self.values > 400_000:
            self.fail("value count limit exceeded")
        self.skip()
        if self.pos >= len(self.text):
            self.fail("unexpected end of input")
        c = self.text[self.pos]
        if c in "\"'":
            return self.string()
        if c == "{":
            return self.table(depth)
        match = re.match(r"-?(?:\d+\.\d*|\d+)(?:[eE][+-]?\d+)?", self.text[self.pos :])
        if match:
            raw = match[0]
            self.pos += len(raw)
            try:
                if any(x in raw for x in ".eE"):
                    number = float(raw)
                else:
                    number = int(raw)
            except (ValueError, OverflowError):
                self.fail("numeric literal cannot be represented")
            if isinstance(number, float) and not math.isfinite(number):
                self.fail("non-finite numeric literal is not supported")
            return number
        for word, result in (("true", True), ("false", False), ("nil", None)):
            match = re.match(word + r"\b", self.text[self.pos :])
            if match:
                self.pos += len(word)
                return result
        self.fail(
            "expected literal value; expressions and executable Lua are not allowed"
        )

    def table(self, depth: int):
        self.expect("{")
        result = {}
        next_array_key = 1
        only_implicit = True
        while not self.take("}"):
            self.skip()
            if self.take("["):
                key = self.value(depth + 1)
                if not isinstance(key, (int, str)) or isinstance(key, bool):
                    self.fail("table keys must be strings or integers")
                self.expect("]")
                self.expect("=")
                only_implicit = False
                item = self.value(depth + 1)
            else:
                match = re.match(r"([A-Za-z_][A-Za-z_0-9]*)\s*=", self.text[self.pos :])
                if match:
                    key = match[1]
                    self.pos += len(match[0])
                    only_implicit = False
                    item = self.value(depth + 1)
                else:
                    key = next_array_key
                    next_array_key += 1
                    item = self.value(depth + 1)
            if key in result:
                self.fail(f"duplicate table key {key!r}; do not silently overwrite")
            result[key] = item
            self.skip()
            if self.take(",") or self.take(";"):
                continue
            if self.pos >= len(self.text) or self.text[self.pos] != "}":
                self.fail("expected table separator or closing brace")
        if only_implicit:
            return list(result.values())
        return result

    def read(self):
        self.skip()
        if not re.match(r"return\b", self.text[self.pos :]):
            self.fail("module must return a single literal table")
        self.pos += len("return")
        result = self.value()
        if not isinstance(result, (dict, list)):
            self.fail("root must be a table")
        self.take(";")
        self.skip()
        if self.pos != len(self.text):
            self.fail("trailing expressions are not allowed")
        return result


def read_table(text: str):
    return LuaLiteral(text).read()
