using System.Reflection;

namespace AppZC;

/// <summary>
/// 运行时版本信息。
/// Assembly 文件版本来自 csproj 的 1.0.* 通配符；
/// Display 是业务友好的格式 26.085.O30（年序号.年中第几天.小时字母分钟）。
/// </summary>
public static class AppVersion
{
	/// <summary>文件版本，如 "1.0.10240.45678"</summary>
	public static string Full { get; }

	/// <summary>显示版本，如 "26.085.O30"（大版本.天数.小时字母+分钟）</summary>
	public static string Display { get; }

	/// <summary>带前缀 "v26.085.P30"</summary>
	public static string DisplayWithPrefix => "v" + Display;

	static AppVersion()
	{
		var asm = Assembly.GetEntryAssembly();
		Full = asm?.GetName().Version?.ToString() ?? "0.0.0.0";

		// 从生成文件读原始时间戳，格式化为业务版本号
		try { Display = FormatBuildVersion(BuildVersion.Value); }
		catch { Display = Full; }
	}

	/// <summary>
	/// 将 "26.085.1430" 转为 "26.085.P30"（小时 0-23 → A-Z 去掉 I/O）。
	/// </summary>
	private static string FormatBuildVersion(string raw)
	{
		var parts = raw.Split('.');
		if (parts.Length != 3) return raw;

		var major = parts[0];
		var day = parts[1];

		var timePart = parts[2];
		if (timePart.Length < 3) return raw;

		var hourPart = timePart[..^2];
		var minutePart = timePart[^2..];

		if (!int.TryParse(hourPart, out var hour) || hour < 0 || hour > 23)
			return raw;

		// A-Z 去掉 I 和 O，刚好 24 个字母对应 0-23 小时
		const string hourLetters = "ABCDEFGHJKLMNPQRSTUVWXYZ";
		var hourLetter = hourLetters[hour];

		return $"{major}.{day}.{hourLetter}{minutePart}";
	}
}
