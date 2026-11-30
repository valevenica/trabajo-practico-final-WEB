using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace StockManufactura.Application.Resources
{
    /// <summary>
    /// Columnas de una lista de precios de proveedor (numeradas desde 1, como en Excel) y la fila de encabezado (0 si la
    /// planilla no tiene encabezado). <see cref="Resumen"/> explica al usuario qué columnas se tomaron.
    /// </summary>
    public sealed record ColumnasListaPrecios(int FilaEncabezado, int Codigo, int Precio, int? Descripcion, string Resumen)
    {
        /// <summary>
        /// Reconoce las columnas a partir de las primeras filas de la hoja (texto de cada celda). Primero por los
        /// encabezados (busca, en las primeras filas, la que nombra el código y el precio, y también la descripción);
        /// si no los hay, por el contenido: el precio es la columna numérica más a la derecha, el código la primera
        /// columna con datos y la descripción la de textos más largos.
        /// </summary>
        public static ColumnasListaPrecios Detectar(IReadOnlyList<IReadOnlyList<string>> filas)
        {
            ArgumentNullException.ThrowIfNull(filas);

            // 1) Encabezados: la primera de las 10 primeras filas que nombra una columna de código y otra de precio.
            for (var f = 0; f < Math.Min(10, filas.Count); f++)
            {
                var celdas = filas[f];
                int? codigo = null, precio = null;
                var descripciones = new List<int>();
                for (var c = 0; c < celdas.Count; c++)
                {
                    var palabras = CoincidenciaInsumo.Palabras(celdas[c]);
                    if (palabras.Count == 0) { continue; }

                    if (codigo is null && palabras.Overlaps(PalabrasCodigo) && !palabras.Overlaps(PalabrasDescartarCodigo)) { codigo = c; }
                    else if (precio is null && palabras.Overlaps(PalabrasPrecio)) { precio = c; }
                    else if (palabras.Overlaps(PalabrasDescripcion)) { descripciones.Add(c); }
                }

                // «Artículo» puede ser el código: si no hay otra columna de código, se toma como tal.
                if (codigo is null && precio is not null
                    && descripciones.FirstOrDefault(c => CoincidenciaInsumo.Palabras(celdas[c]).Contains("articulo"), -1) is var articulo and >= 0)
                {
                    codigo = articulo;
                    descripciones.Remove(articulo);
                }

                if (codigo is not null && precio is not null)
                {
                    return Crear(f + 1, codigo.Value, precio.Value, descripciones.Count > 0 ? descripciones[0] : null, celdas, "encabezados");
                }
            }

            // 2) Contenido: sin encabezados reconocibles, se analizan las filas de datos (la primera se toma como encabezado
            //    si no tiene números en la columna de precio).
            return PorContenido(filas);
        }

        private static ColumnasListaPrecios PorContenido(IReadOnlyList<IReadOnlyList<string>> filas)
        {
            var ancho = filas.Count == 0 ? 0 : filas.Max(f => f.Count);
            var datos = filas.Skip(1).Take(30).ToList();
            if (ancho < 2 || datos.Count == 0)
            {
                throw new InvalidOperationException("No se encontraron las columnas de código y precio en la planilla.");
            }

            string Celda(IReadOnlyList<string> fila, int c) => c < fila.Count ? (fila[c] ?? string.Empty).Trim() : string.Empty;

            var columnas = Enumerable.Range(0, ancho).Select(c =>
            {
                var valores = datos.Select(f => Celda(f, c)).Where(v => v.Length > 0).ToList();
                var completas = (double)valores.Count / datos.Count;
                var numericas = valores.Count == 0 ? 0 : (double)valores.Count(v => EsNumero(v)) / valores.Count;
                var largo = valores.Count == 0 ? 0 : valores.Average(v => v.Length);
                return (Indice: c, Completas: completas, Numericas: numericas, Largo: largo);
            }).ToList();

            var candidatosPrecio = columnas.Where(x => x.Completas >= 0.6 && x.Numericas >= 0.8).ToList();
            if (candidatosPrecio.Count == 0)
            {
                throw new InvalidOperationException("No se encontró una columna de precios en la planilla.");
            }

            var precio = candidatosPrecio.Max(x => x.Indice);
            var codigo = columnas.Where(x => x.Indice != precio && x.Completas >= 0.6).Select(x => (int?)x.Indice).FirstOrDefault()
                ?? throw new InvalidOperationException("No se encontró una columna de códigos en la planilla.");
            int? descripcion = columnas
                .Where(x => x.Indice != precio && x.Indice != codigo && x.Completas >= 0.6 && x.Numericas < 0.5 && x.Largo >= 6)
                .OrderByDescending(x => x.Largo)
                .Select(x => (int?)x.Indice)
                .FirstOrDefault();

            var conEncabezado = filas.Count > 1 && !EsNumero(Celda(filas[0], precio));
            return Crear(conEncabezado ? 1 : 0, codigo, precio, descripcion, conEncabezado ? filas[0] : Array.Empty<string>(), "contenido");
        }

        private static ColumnasListaPrecios Crear(int filaEncabezado, int codigo, int precio, int? descripcion, IReadOnlyList<string> encabezado, string criterio)
        {
            string Nombre(int c)
            {
                var titulo = c < encabezado.Count ? (encabezado[c] ?? string.Empty).Trim() : string.Empty;
                return titulo.Length > 0 ? $"{Letra(c)} «{titulo}»" : Letra(c);
            }

            var resumen = $"Columnas tomadas por {criterio}: código {Nombre(codigo)}, precio {Nombre(precio)}"
                + (descripcion is { } d ? $", descripción {Nombre(d)}" : ", sin descripción") + ".";
            return new ColumnasListaPrecios(filaEncabezado, codigo + 1, precio + 1, descripcion + 1, resumen);
        }

        private static string Letra(int indice)
        {
            var letra = string.Empty;
            for (var n = indice + 1; n > 0; n = (n - 1) / 26)
            {
                letra = (char)('A' + (n - 1) % 26) + letra;
            }

            return letra;
        }

        /// <summary>Acepta números con coma o punto decimal y separador de miles, y el signo $.</summary>
        public static bool EsNumero(string texto)
        {
            var t = (texto ?? string.Empty).Replace("$", string.Empty).Replace("USD", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
            return t.Length > 0 && (decimal.TryParse(t, NumberStyles.Number, CultureInfo.InvariantCulture, out _)
                || decimal.TryParse(t, NumberStyles.Number, CultureInfo.GetCultureInfo("es-AR"), out _));
        }

        private static readonly HashSet<string> PalabrasCodigo = new(StringComparer.Ordinal) { "codigo", "cod", "sku", "ref", "referencia", "code", "id" };
        private static readonly HashSet<string> PalabrasDescartarCodigo = new(StringComparer.Ordinal) { "barra", "barras", "ean", "postal" };
        private static readonly HashSet<string> PalabrasPrecio = new(StringComparer.Ordinal) { "precio", "precios", "price", "importe", "valor", "costo", "pu", "unitario", "unit" };
        private static readonly HashSet<string> PalabrasDescripcion = new(StringComparer.Ordinal) { "descripcion", "detalle", "producto", "nombre", "articulo", "item", "denominacion", "description" };
    }
}
