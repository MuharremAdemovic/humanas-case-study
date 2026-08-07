using System.Security.Cryptography;

namespace ProfileLink.Services;

public static class IdGenerator
{
    // 0/O, 1/l/I gibi karışan karakterler alfabede yok —
    // ID biri tarafından okunup elle yazılırsa hata çıkmasın
    private const string Alphabet = "23456789abcdefghijkmnopqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ";
    private const int Length = 10;

    public static string NewId()
    {
        var chars = new char[Length];
        for (var i = 0; i < Length; i++)
            chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return new string(chars);
    }
}