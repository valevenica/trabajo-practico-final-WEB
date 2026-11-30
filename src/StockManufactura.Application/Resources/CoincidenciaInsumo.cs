using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace StockManufactura.Application.Resources
{
    /// <summary>
    /// Sugiere el insumo que corresponde a un renglón de factura cuando el código no coincide, comparando la descripción
    /// del renglón con el nombre de cada insumo. Se ignoran mayúsculas, tildes y palabras de enlace («de», «con», …).
    /// </summary>
    public static class CoincidenciaInsumo
    {
        /// <summary>Proporción mínima de las palabras del nombre del insumo que deben aparecer en la descripción.</summary>
        public const double UmbralMinimo = 0.75;

        private static readonly HashSet<string> PalabrasDeEnlace = new(StringComparer.Ordinal)
        {
            "de", "del", "la", "las", "el", "los", "con", "y", "e", "en", "para", "por", "x", "a", "al", "sin", "un", "una"
        };

        /// <summary>
        /// Devuelve el id del insumo cuyo nombre mejor coincide con la descripción, o <c>null</c> si ninguno alcanza el umbral
        /// o si dos insumos empatan en el mejor puntaje (en ese caso la elección queda en manos del usuario).
        /// </summary>
        public static Guid? Sugerir(string descripcion, IEnumerable<(Guid Id, string Nombre)> insumos)
        {
            var palabrasDescripcion = Palabras(descripcion);
            if (palabrasDescripcion.Count == 0)
            {
                return null;
            }

            var puntajes = insumos
                .Select(i => (i.Id, Puntaje: Puntaje(Palabras(i.Nombre), palabrasDescripcion)))
                .Where(x => x.Puntaje >= UmbralMinimo)
                .OrderByDescending(x => x.Puntaje)
                .ToList();

            if (puntajes.Count == 0 || (puntajes.Count > 1 && puntajes[1].Puntaje >= puntajes[0].Puntaje))
            {
                return null;
            }

            return puntajes[0].Id;
        }

        private static double Puntaje(IReadOnlyCollection<string> palabrasInsumo, HashSet<string> palabrasDescripcion)
        {
            if (palabrasInsumo.Count == 0)
            {
                return 0;
            }

            var comunes = palabrasInsumo.Count(palabrasDescripcion.Contains);
            // Un insumo de nombre compuesto necesita al menos dos palabras en común: una sola («cera») es demasiado ambigua.
            if (comunes < 2 && palabrasInsumo.Count > 1)
            {
                return 0;
            }

            return (double)comunes / palabrasInsumo.Count;
        }

        internal static HashSet<string> Palabras(string texto)
        {
            var normalizado = SinTildes((texto ?? string.Empty).ToLowerInvariant());
            var palabras = new HashSet<string>(StringComparer.Ordinal);
            var actual = new StringBuilder();
            foreach (var c in normalizado + " ")
            {
                if (char.IsLetterOrDigit(c))
                {
                    actual.Append(c);
                    continue;
                }

                if (actual.Length > 0)
                {
                    var palabra = actual.ToString();
                    if (!PalabrasDeEnlace.Contains(palabra))
                    {
                        palabras.Add(palabra);
                    }

                    actual.Clear();
                }
            }

            return palabras;
        }

        private static string SinTildes(string texto)
        {
            var descompuesto = texto.Normalize(NormalizationForm.FormD);
            var resultado = new StringBuilder(descompuesto.Length);
            foreach (var c in descompuesto)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    resultado.Append(c);
                }
            }

            return resultado.ToString().Normalize(NormalizationForm.FormC);
        }
    }
}
