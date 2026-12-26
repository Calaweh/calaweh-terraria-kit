// Unpacks pictures of the game, only to measure them. usage: XnbReader OUTPUT_FOLDER FILE.xnb...
// Writes NAME_WIDTH_HEIGHT.rgba. Used by compare_size.py.
using System.Reflection;
using System.Text;

const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
Type decoder = Assembly.Load("FNA").GetType("Microsoft.Xna.Framework.Content.LzxDecoder", throwOnError: true);
foreach (string path in args[1..])
{
	byte[] data = File.ReadAllBytes(path);
	bool compressed = (data[5] & 0x80) != 0;
	using BinaryReader reader = new(new MemoryStream(compressed ? Unpack(data) : data[10..]), Encoding.UTF8);
	int readers = reader.Read7BitEncodedInt();
	for (int i = 0; i < readers; i++)
	{
		reader.ReadString();
		reader.ReadInt32();
	}
	reader.Read7BitEncodedInt(); // Shared resources.
	reader.Read7BitEncodedInt(); // Kind of content.
	reader.ReadInt32(); // Colour format.
	int width = reader.ReadInt32(), height = reader.ReadInt32();
	reader.ReadInt32(); // Smaller copies.
	File.WriteAllBytes($"{args[0]}/{Path.GetFileNameWithoutExtension(path)}_{width}_{height}.rgba", reader.ReadBytes(reader.ReadInt32()));
}

byte[] Unpack(byte[] data)
{
	object lzx = Activator.CreateInstance(decoder, Hidden, null, [16], null);
	MethodInfo decompress = decoder.GetMethod("Decompress", Hidden);
	MemoryStream input = new(data) { Position = 14 }, output = new();
	while (input.Position < data.Length)
	{
		int high = input.ReadByte(), low = input.ReadByte(), block = high << 8 | low, frame = 0x8000;
		if (high == 0xFF)
		{
			frame = low << 8 | input.ReadByte();
			block = input.ReadByte() << 8 | input.ReadByte();
		}
		if (block == 0 || frame == 0)
			break;
		long start = input.Position;
		decompress.Invoke(lzx, [input, block, output, frame]);
		input.Position = start + block;
	}
	return output.ToArray();
}
