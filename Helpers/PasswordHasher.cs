using System;
using System.Security.Cryptography;

namespace LuminaKids.Helpers
{
    /// <summary>
    /// Hash de contraseñas usando PBKDF2 con SHA256.
    /// Formato del hash guardado en BD:
    ///   $pbkdf2$<iterations>$<saltBase64>$<keyBase64>
    ///
    /// Migración: el login soporta tanto el formato hasheado como contraseñas
    /// viejas en texto plano. Cuando un usuario con contraseña vieja entra,
    /// VerifyAndUpgrade() lo detecta y devuelve el nuevo hash para guardarlo.
    /// El usuario no nota nada.
    /// </summary>
    public static class PasswordHasher
    {
        // 100k iteraciones es el rango razonable para 2024-2026 según OWASP.
        // Más alto = más lento pero más seguro contra fuerza bruta.
        private const int Iterations = 100_000;
        private const int SaltBytes = 16;
        private const int KeyBytes = 32;
        private const string Prefix = "$pbkdf2$";

        /// <summary>Genera un hash nuevo a partir de la contraseña en claro.</summary>
        public static string Hash(string password)
        {
            if (password == null) throw new ArgumentNullException(nameof(password));

            byte[] salt = RandomNumberGenerator.GetBytes(SaltBytes);
            byte[] key  = DeriveKey(password, salt, Iterations);
            return $"{Prefix}{Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(key)}";
        }

        /// <summary>
        /// Verifica una contraseña. Devuelve:
        ///   - isValid: si la contraseña es correcta
        ///   - needsUpgrade: si la contraseña almacenada estaba en texto plano
        ///     y conviene actualizarla a hash. El llamador debe guardar Hash(password)
        ///     en BD si needsUpgrade es true.
        /// </summary>
        public static (bool isValid, bool needsUpgrade) Verify(string password, string? stored)
        {
            if (string.IsNullOrEmpty(stored)) return (false, false);

            // Caso 1: hash en formato nuevo
            if (stored.StartsWith(Prefix))
            {
                var parts = stored.Split('$');
                // Esperamos: ["", "pbkdf2", "<iters>", "<salt>", "<key>"]
                if (parts.Length != 5) return (false, false);
                if (!int.TryParse(parts[2], out int iters)) return (false, false);

                try
                {
                    byte[] salt   = Convert.FromBase64String(parts[3]);
                    byte[] keyExp = Convert.FromBase64String(parts[4]);
                    byte[] keyAct = DeriveKey(password, salt, iters);
                    bool eq = CryptographicOperations.FixedTimeEquals(keyExp, keyAct);
                    return (eq, false);
                }
                catch
                {
                    return (false, false);
                }
            }

            // Caso 2: legacy en texto plano. Comparar y, si coincide,
            // pedir upgrade al hash nuevo.
            bool match = string.Equals(password, stored, StringComparison.Ordinal);
            return (match, match);
        }

        private static byte[] DeriveKey(string password, byte[] salt, int iterations)
        {
            using var pbkdf2 = new Rfc2898DeriveBytes(password, salt, iterations, HashAlgorithmName.SHA256);
            return pbkdf2.GetBytes(KeyBytes);
        }

        /// <summary>True si el string es ya un hash en nuestro formato.</summary>
        public static bool IsHashed(string? s) => s != null && s.StartsWith(Prefix);
    }
}
