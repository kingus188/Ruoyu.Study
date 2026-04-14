using System;
using System.Security.Cryptography;

try {
    var a = new byte[5];
    var b = new byte[6];
    Console.WriteLine(CryptographicOperations.FixedTimeEquals(a, b));
} catch (Exception ex) {
    Console.WriteLine(ex.Message);
}
