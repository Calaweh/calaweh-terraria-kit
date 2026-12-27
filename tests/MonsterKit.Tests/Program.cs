using System;
using System.Linq;
using System.Reflection;

namespace MonsterKit.Tests;

[AttributeUsage(AttributeTargets.Method)]
public class TestAttribute(string requirement) : Attribute
{
	public string Requirement => requirement;
}

public static class Check
{
	public static void True(bool condition, string message)
	{
		if (!condition)
			throw new Exception(message);
	}

	public static void Equal<T>(T expected, T actual, string what) => True(Equals(expected, actual), $"{what}: expected {expected}, got {actual}");
}

// A small runner instead of a test framework, so nothing has to be downloaded.
public static class Program
{
	public static int Main(string[] args)
	{
		int failed = 0;
		var tests = Assembly.GetExecutingAssembly().GetTypes()
			.SelectMany(type => type.GetMethods(BindingFlags.Static | BindingFlags.Public))
			.Select(method => (method, test: method.GetCustomAttribute<TestAttribute>()))
			.Where(t => t.test != null && (args.Length == 0 || args.Any(start => t.test.Requirement.StartsWith(start)))) // For example: dotnet run -- X Y1
			.OrderBy(t => t.test.Requirement, StringComparer.Ordinal)
			.ToArray();

		foreach (var (method, test) in tests)
		{
			string result = "PASS";
			try
			{
				method.Invoke(null, null);
			}
			catch (TargetInvocationException e)
			{
				failed++;
				result = e.InnerException is NotImplementedException ? "TODO" : "FAIL";
				if (result == "FAIL")
					result += $" ({e.InnerException!.Message})";
			}
			Console.WriteLine($"{test.Requirement,-3} {method.Name,-55} {result}");
		}

		Console.WriteLine($"{tests.Length - failed} of {tests.Length} passed");
		return failed == 0 ? 0 : 1;
	}
}
