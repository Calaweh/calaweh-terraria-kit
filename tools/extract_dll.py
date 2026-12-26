"""Takes the .dll out of a .tmod file, which is needed to build a mod that uses that other mod. usage: extract_dll.py MOD.tmod OUTPUT.dll"""
import struct
import sys
import zlib


def main(source, target):
    with open(source, "rb") as file:
        data = file.read()
    if data[:4] != b"TMOD":
        raise SystemExit(source + " is not a .tmod file")
    offset = 4

    def text():
        nonlocal offset
        length = data[offset]  # All names in these files are shorter than 128 bytes.
        offset += 1 + length
        return data[offset - length:offset].decode()

    def number():
        nonlocal offset
        offset += 4
        return struct.unpack_from("<i", data, offset - 4)[0]

    text()  # tModLoader version
    offset += 20 + 256 + 4  # hash, signature, size
    name = text()
    text()  # mod version
    files = [(text(), number(), number()) for _ in range(number())]
    for path, size, stored in files:
        if path == name + ".dll":
            content = data[offset:offset + stored]
            with open(target, "wb") as file:
                file.write(content if stored == size else zlib.decompress(content, -15))
            return
        offset += stored
    raise SystemExit(f"{name}.dll was not found in {source}")


if __name__ == "__main__":
    main(*sys.argv[1:])
