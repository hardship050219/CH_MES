using System.Security.Cryptography;
using System.Text;
using SqlSugar;

namespace AppZC.Models.DB;

[SugarTable("users")]
public class User
{
	// 静态盐值——生产环境应改为每个用户独立的随机盐
	private const string StaticSalt = "AppZC@2025";

	[SugarColumn(IsPrimaryKey = true, IsIdentity = true)]
	public int Id { get; set; }

	[SugarColumn(ColumnName = "name", Length = 50, IsNullable = true)]
	public string? Name { get; set; }

	[SugarColumn(ColumnName = "account", Length = 50, IsNullable = true)]
	public string? Account { get; set; }

	/// <summary>SHA256 哈希后的密码，不直接存明文</summary>
	[SugarColumn(ColumnName = "password", Length = 128, IsNullable = true)]
	public string? Password { get; set; }

	[SugarColumn(ColumnName = "phone", Length = 50, IsNullable = true)]
	public string? Phone { get; set; }

	/// <summary>对明文做 SHA256(plain + salt) 并写入 Password 字段</summary>
	public void SetPassword(string plain)
	{
		Password = Hash(plain);
	}

	/// <summary>验证明文密码是否与存储的哈希一致</summary>
	public bool VerifyPassword(string plain)
	{
		return Password == Hash(plain);
	}

	private static string Hash(string input)
	{
		var raw = Encoding.UTF8.GetBytes(input + StaticSalt);
		var hash = SHA256.HashData(raw);
		return Convert.ToHexStringLower(hash);
	}
}
