using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MaxaPCStatus.Core;

// Ключът за обновленията на MaxaPCStatus.
//   Podpis klyuch <папка>                     нов ключ (никога не презаписва стар); печата само публичната част
//   Podpis podpishi <инсталатор> <версия> <папка>   прави <инсталатор>.sig
string One(string dir, string mask) => Directory.GetFiles(dir, mask).Single();
string KeyFile = UpdatePackage.App.ToLowerInvariant() + "-update-key.pem", Pass = UpdatePackage.App + " – ключ за подписване на обновления (парола).txt";
if (args is ["klyuch", var dir])
{
    Directory.CreateDirectory(dir);
    string path = Path.Combine(dir, KeyFile);
    if (Directory.GetFiles(dir, "*-update-key.pem").Length > 0) { Console.Error.WriteLine("Вече има ключ, не го презаписвам."); return 1; }
    string password = RandomNumberGenerator.GetString("ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789", 28);
    using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    File.WriteAllText(path, key.ExportEncryptedPkcs8PrivateKeyPem(password, new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 600_000)));
    string pub = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
    File.WriteAllText(Path.Combine(dir, UpdatePackage.App.ToLowerInvariant() + "-update-key.pub.txt"), pub + "\r\n");
    File.WriteAllText(Path.Combine(dir, Pass), $"{password}\r\n\r\nГоре (първият ред) е паролата на ключа за обновленията на MaxaPCStatus ({KeyFile} в тази папка).\r\nНаправен на {DateTime.Now:dd.MM.yyyy HH:mm} на {Environment.MachineName}. build.mjs подписва с него инсталатора.\r\nНе се трие: без него инсталираните програми не могат да се обновяват.\r\nАко попадне у чужд човек, трябва нов ключ.\r\n", new UTF8Encoding(true));
    Console.WriteLine(pub);
    return 0;
}
if (args is ["podpishi", var setup, var version, var folder])
{
    using var key = ECDsa.Create();
    key.ImportFromEncryptedPem(File.ReadAllText(One(folder, "*-update-key.pem")), File.ReadLines(One(folder, "*(парола).txt")).First().Trim());
    var file = File.ReadAllBytes(setup);
    var sig = UpdatePackage.Sign(file, version, key);
    if (UpdatePackage.Check(file, sig, UpdatePackage.TrustedKeys) is { } why) { Console.Error.WriteLine("Подписът не минава: " + why); return 1; }
    File.WriteAllText(setup + ".sig", JsonSerializer.Serialize(sig, new JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine($"Подписан: {Path.GetFileName(setup)}, ключ {sig.KeyId}");
    return 0;
}
return 2;
