"""A slow, unreliable network between simulated players and a server on this computer.

TCP never loses data: a lost packet arrives late, and everything behind it has to wait. That is what players notice, so
that is what this does. Run this file to check that the delays are right.
"""
import asyncio
import random
import socket
import statistics
import threading
import time

SEGMENT = 1460  # Bytes in one network packet.


class Network:
    """Connect to `port` instead of the server. Times are in milliseconds, `loss` is a fraction (0.01 = 1%)."""

    def __init__(self, server_port, round_trip=0, jitter=0, loss=0, seed=0):
        self.server_port, self.round_trip, self.jitter, self.loss = server_port, round_trip, jitter, loss
        self.random = random.Random(seed)
        self.blocked_until = {}  # port of the player's connection -> time
        self.loop = asyncio.new_event_loop()
        started = threading.Event()
        threading.Thread(target=self._run, args=(started,), daemon=True).start()
        started.wait()

    def cut(self, player_socket, seconds):
        """Nothing gets through in either direction for a while, as when Wi-Fi drops out."""
        self.blocked_until[player_socket.getsockname()[1]] = time.monotonic() + seconds

    def is_cut(self, player_socket):
        return time.monotonic() < self.blocked_until.get(player_socket.getsockname()[1], 0)

    def _run(self, started):
        asyncio.set_event_loop(self.loop)
        listener = self.loop.run_until_complete(asyncio.start_server(self._connect, "127.0.0.1", 0))
        self.port = listener.sockets[0].getsockname()[1]
        started.set()
        self.loop.run_forever()

    async def _connect(self, player_in, player_out):
        player = player_out.get_extra_info("peername")[1]
        try:
            server_in, server_out = await asyncio.open_connection("127.0.0.1", self.server_port)
        except OSError:
            player_out.close()
            return
        await asyncio.gather(self._carry(player_in, server_out, player), self._carry(server_in, player_out, player))

    def _delay(self, size):
        delay = self.round_trip / 2 + self.random.uniform(0, self.jitter)
        # A lost packet is noticed and sent again after about one round trip, but never sooner than 200 ms.
        for _ in range(0, size, SEGMENT):
            if self.random.random() < self.loss:
                delay += max(200, self.round_trip)
        return delay / 1000

    async def _carry(self, source, target, player):
        waiting = asyncio.Queue()

        async def deliver():
            while True:
                arrival, data = await waiting.get()
                while (wait := max(arrival, self.blocked_until.get(player, 0)) - time.monotonic()) > 0:
                    await asyncio.sleep(wait)
                if not data:
                    break
                target.write(data)
                await target.drain()

        delivery = asyncio.ensure_future(self._quietly(deliver(), target))
        arrival = 0
        try:
            while True:
                data = await source.read(65536)
                arrival = max(arrival, time.monotonic() + self._delay(len(data)))  # Never overtakes earlier data.
                waiting.put_nowait((arrival, data))
                if not data:
                    break
        except OSError:
            waiting.put_nowait((0, b""))
        await delivery

    @staticmethod
    async def _quietly(work, target):
        try:
            await work
        except OSError:
            pass
        finally:
            target.close()


def _echo_server():
    listener = socket.create_server(("127.0.0.1", 0))

    def serve(connection):
        while data := connection.recv(65536):
            connection.sendall(data)

    def accept():
        while True:
            threading.Thread(target=serve, args=(listener.accept()[0],), daemon=True).start()

    threading.Thread(target=accept, daemon=True).start()
    return listener.getsockname()[1]


def _round_trips(network, count):
    times = []
    with socket.create_connection(("127.0.0.1", network.port)) as player:
        for i in range(count):
            message = i.to_bytes(4, "little")
            start = time.monotonic()
            player.sendall(message)
            assert player.recv(4) == message, "data was damaged"
            times.append((time.monotonic() - start) * 1000)
    return times


def _self_test():
    port = _echo_server()
    direct = statistics.median(_round_trips(Network(port), 50))
    slow = statistics.median(_round_trips(Network(port, round_trip=100), 20))
    lossy = max(_round_trips(Network(port, round_trip=10, loss=0.2, seed=1), 30))
    network = Network(port)
    with socket.create_connection(("127.0.0.1", network.port)) as player:
        network.cut(player, 0.5)
        start = time.monotonic()
        player.sendall(b"x")
        player.recv(1)
        cut = (time.monotonic() - start) * 1000
    results = {
        f"no delay: {direct:.1f} ms": direct < 5,
        f"100 ms: {slow:.1f} ms": 98 < slow < 110,
        f"lost packets, slowest: {lossy:.0f} ms": lossy > 200,
        f"connection cut for 500 ms: {cut:.0f} ms": 490 < cut < 560,
    }
    for text, passed in results.items():
        print("PASS" if passed else "FAIL", " network simulator,", text)
    return all(results.values())


if __name__ == "__main__":
    raise SystemExit(0 if _self_test() else 1)
