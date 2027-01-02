"""Starts a real tModLoader server and connects simulated players. Used by perf_gate.py and multiplayer_test.py."""
import json
import os
import shutil
import socket
import struct
import subprocess
import signal
import sys
import tempfile
import threading
import time
import uuid

VERSION = "tModLoader v2026.10.3.1!2026.10.3"
TRAVEL_MOD = "SubworldLibrary"
MAIN_WORLD = 65535


def wait_for(condition, seconds):
    end = time.time() + seconds
    while time.time() < end:
        if condition():
            return True
        time.sleep(0.05)
    return bool(condition())


signal.signal(signal.SIGTERM, lambda *_: sys.exit(143))  # A test that is stopped still stops its servers.


def end_leftover(config):
    """Ends a server with the same settings file, which a stopped test has left behind. It would keep the port."""
    for number in filter(str.isdigit, os.listdir("/proc")):
        try:
            with open(f"/proc/{number}/cmdline", "rb") as file:
                words = file.read().decode(errors="replace").split("\0")
            if "tModLoader.dll" in words and config in words:
                os.kill(int(number), signal.SIGKILL)
                time.sleep(1)
        except OSError:
            pass  # It has ended in the meantime.


def with_needed(mods):
    """These mods and all of ours without which they do not load."""
    result = []
    for mod in mods:
        path = f"{os.path.dirname(os.path.dirname(os.path.abspath(__file__)))}/mods/{mod}/build.txt"
        needs = []
        if os.path.exists(path):
            with open(path) as file:
                needs = [name.split("@")[0].strip() for line in file if line.startswith("modReferences") for name in line.split("=")[1].split(",")]
        for name in with_needed(needs) + [mod]:
            if name not in result:
                result.append(name)
    return result


class Server:
    """`work` holds tml-run/ (unpacked tModLoader) and save2/Mods/ (compiled mods)."""

    def __init__(self, work, world, port, mods, configs, size=1, seed="monsterkit", variables=None):
        self.port = port
        self.folder = f"{work}/gate-{port}"
        os.makedirs(self.folder + "/save/Mods", exist_ok=True)
        os.makedirs(self.folder + "/save/ModConfigs", exist_ok=True)
        os.makedirs(self.folder + "/worlds", exist_ok=True)
        mods = with_needed(mods)
        for mod in mods:
            shutil.copy(f"{work}/save2/Mods/{mod}.tmod", self.folder + "/save/Mods/")
        with open(self.folder + "/save/Mods/enabled.json", "w") as file:
            json.dump(mods, file)
        for name, values in configs.items():
            with open(f"{self.folder}/save/ModConfigs/{name}.json", "w") as file:
                json.dump(values, file)
        create = ""
        if world:
            for extension in ("wld", "twld"):
                shutil.copy(world[:-3] + extension, f"{self.folder}/worlds/w.{extension}")
        else:
            create = f"autocreate={size}\nworldname=w\nseed={seed}\n"  # Only used when the world does not exist yet.
        with open(self.folder + "/server.txt", "w") as file:
            file.write(create + f"world={self.folder}/worlds/w.wld\nmaxplayers=32\nport={port}\nupnp=0\nsecure=0\nip=127.0.0.1\n")

        self.probe = self.folder + "/probe"
        self.log = self.folder + "/out.txt"
        # World servers find each other through files here, so two tests at the same time need different folders. It must be a short path.
        self.temporary = tempfile.mkdtemp(prefix="wt", dir="/tmp")
        environment = dict(os.environ, PROBE=self.probe, TMPDIR=self.temporary, DOTNET_GCHeapHardLimit="0xC0000000", **(variables or {}))
        end_leftover(self.folder + "/server.txt")
        self.process = subprocess.Popen(
            ["dotnet", "tModLoader.dll", "-server", "-config", self.folder + "/server.txt", "-tmlsavedirectory", self.folder + "/save"],
            cwd=work + "/tml-run", env=environment, stdin=subprocess.PIPE, stdout=open(self.log, "wb"), stderr=subprocess.STDOUT)
        if not wait_for(lambda: "Server started" in self.output() or self.process.poll() is not None, 240) or self.process.poll() is not None:
            self.stop()
            raise SystemExit("the server did not start, see " + self.log)

    def output(self):
        with open(self.log, "rb") as file:
            return file.read().decode(errors="replace")

    def command(self, text):
        self.process.stdin.write(text.encode() + b"\n")
        self.process.stdin.flush()

    def ask(self, request, answer):
        """Creates a file for the probe and returns the contents of the file it answers with."""
        if os.path.exists(self.probe + answer):
            os.remove(self.probe + answer)
        if request:
            open(self.probe + request, "w").close()
        if not wait_for(lambda: os.path.exists(self.probe + answer), 10):
            raise SystemExit("the probe did not answer")
        with open(self.probe + answer) as file:
            return file.read()

    def stop(self):
        if self.process.poll() is None:
            try:
                self.command("exit")
                self.process.wait(40)
            except (OSError, subprocess.TimeoutExpired):
                self.process.kill()
        shutil.rmtree(self.temporary, ignore_errors=True)


class Bot:
    """A player who joins and stands still, walks at `speed` tiles per second, or travels to another world."""

    def __init__(self, port, name):
        self.name, self.id, self.speed, self.interval, self.x = name, None, 0, 0.1, None
        self.ready = self.gone = False
        self.received = 0
        self.monsters = {}  # slot -> last raw monster packet
        self.updates = {}  # slot -> monster packets received
        self.players = set()  # The others this player can see.
        self.mods = None
        self.world = None  # (name, width, height)
        self.kicked = None
        self.lock = threading.Lock()
        self.socket = socket.create_connection(("127.0.0.1", port))
        self.send(1, self.text(VERSION))
        threading.Thread(target=self.read, daemon=True).start()
        threading.Thread(target=self.report_position, daemon=True).start()
        if not wait_for(lambda: self.ready or self.gone, 20) or self.gone:
            raise SystemExit(f"{name} could not join: " + (f"the server closed the connection {self.kicked or ''}" if self.gone else "no answer in 20 s"))

    @staticmethod
    def text(value):
        return bytes([len(value)]) + value.encode()

    def send(self, kind, body=b""):
        with self.lock:
            self.socket.sendall(struct.pack("<HB", len(body) + 3, kind) + body)

    def travel(self, world=0):
        """Asks to go to another world, or back with MAIN_WORLD. `ready` is true again after arriving."""
        self.send(250, bytes([self.mods.index(TRAVEL_MOD)]) + struct.pack("<H", world))

    def leave(self):
        self.gone = True
        self.socket.close()

    def report_position(self):
        while not self.gone:
            time.sleep(self.interval)
            if self.ready:
                self.x = (self.spawn[0] if self.x is None else self.x) + self.speed * self.interval
                try:
                    self.send(13, bytes([self.id, 0, 0, 0, 0, 0]) + struct.pack("<ff", self.x * 16, self.spawn[1] * 16 - 48))
                except OSError:
                    return

    def take(self, count):
        data = b""
        while len(data) < count:
            part = self.socket.recv(count - len(data))
            if not part:
                raise EOFError
            data += part
        return data

    def read(self):
        try:
            while True:
                size = struct.unpack("<H", self.take(2))[0]
                packet = self.take(size - 2)
                self.received += size
                self.handle(packet[0], packet[1:])
        except (EOFError, OSError):
            self.gone = True

    def handle(self, kind, body):
        if kind == 251:
            self.send(251)
        elif kind == 2:
            self.kicked = body
        elif kind == 250:
            self.handle_mod_packet(body)
        elif kind == 3:
            self.id = body[0]
            me = bytes([self.id])
            self.send(4, me + b"\0\0" + self.text(self.name) + b"\0" * 4 + b"\x80" * 21 + b"\0\0\0")
            self.send(68, self.text(str(uuid.uuid5(uuid.NAMESPACE_DNS, self.name))))
            self.send(16, me + struct.pack("<hh", 100, 100))
            self.send(42, me + struct.pack("<hh", 20, 20))
            self.send(6)
        elif kind == 7 and not self.ready:
            width, height, *self.spawn = struct.unpack_from("<hhhh", body, 6)
            self.world = (self.read_text(body, 22)[0], width, height)
            self.send(8, struct.pack("<ii", -1, -1) + b"\0")
        elif kind == 49:
            self.send(12, bytes([self.id]) + struct.pack("<hhihh", -1, -1, 0, 0, 0) + b"\0\1")
            self.ready = True
        elif kind == 23:
            slot = struct.unpack_from("<h", body)[0]
            self.monsters[slot] = body
            self.updates[slot] = self.updates.get(slot, 0) + 1
        elif kind == 14 and body[0] != self.id:
            (self.players.add if body[1] else self.players.discard)(body[0])

    def handle_mod_packet(self, body):
        if self.mods is None:
            count, offset = struct.unpack_from("<i", body)[0], 4
            self.mods = []
            try:
                for _ in range(count):
                    name, offset = self.read_text(body, offset)
                    self.mods.append(name)
            except (IndexError, UnicodeDecodeError):
                # The first packet is always the list of the mods. A real player could not read this one either, so say which it was.
                print(f"      {self.name} got this before the list of the mods ({len(body)} bytes): {body[:120]!r}")
                raise
        elif self.mods[body[0]] == TRAVEL_MOD:
            # The server moves this player: forget the old world and confirm, as the real client does.
            self.ready = False
            self.x = self.world = None
            self.monsters.clear()
            self.players.clear()
            self.travel((struct.unpack_from("<H", body, 1)[0] + 32768) % 65536)

    @staticmethod
    def read_text(data, offset):
        length = shift = 0
        while True:
            byte = data[offset]
            offset += 1
            length |= (byte & 127) << shift
            shift += 7
            if byte < 128:
                return data[offset:offset + length].decode(), offset + length
