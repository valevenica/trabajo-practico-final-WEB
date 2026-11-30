using System;
using System.Collections.Generic;
using System.Linq;

namespace StockManufactura.Application.Resources
{
    /// <summary>Proveedor reconocido para una lista de precios y la pista con la que se lo reconoció.</summary>
    public sealed record ProveedorDetectado(Guid ProveedorId, string Motivo);

    /// <summary>
    /// Reconoce el proveedor de una lista de precios sin que el usuario lo elija antes: primero por los códigos del archivo
    /// (los que ya están guardados como código de ese proveedor en algún insumo) y, si no alcanza, por el nombre del archivo
    /// (que contenga el nombre, la razón social o el CUIT del proveedor). Si la pista es ambigua no elige ninguno.
    /// </summary>
    public static class DeteccionProveedor
    {
        public static ProveedorDetectado? Detectar(
            string nombreArchivo,
            IEnumerable<(Guid Id, string Nombre, string RazonSocial, string Cuit)> proveedores,
            IEnumerable<(Guid ProveedorId, string Codigo)> codigosConocidos)
        {
            var lista = proveedores.ToList();
            var activos = lista.Select(p => p.Id).ToHashSet();

            // 1) Códigos del archivo ya vinculados a un proveedor: gana el que más reconoce, si no hay empate.
            var porCodigo = codigosConocidos
                .Where(x => activos.Contains(x.ProveedorId))
                .GroupBy(x => x.ProveedorId)
                .Select(g => (ProveedorId: g.Key, Cantidad: g.Select(x => x.Codigo).Distinct(StringComparer.OrdinalIgnoreCase).Count()))
                .OrderByDescending(x => x.Cantidad)
                .ToList();
            if (porCodigo.Count > 0 && (porCodigo.Count == 1 || porCodigo[0].Cantidad > porCodigo[1].Cantidad))
            {
                return new ProveedorDetectado(porCodigo[0].ProveedorId, $"porque {porCodigo[0].Cantidad} código(s) del archivo ya están cargados para ese proveedor");
            }

            // 2) Nombre del archivo: el CUIT o todas las palabras del nombre (o de la razón social) del proveedor.
            var archivo = System.IO.Path.GetFileNameWithoutExtension(nombreArchivo ?? string.Empty);
            var digitosArchivo = new string(archivo.Where(char.IsDigit).ToArray());
            var palabrasArchivo = CoincidenciaInsumo.Palabras(archivo);

            var candidatos = lista.Where(p =>
            {
                var cuit = new string((p.Cuit ?? string.Empty).Where(char.IsDigit).ToArray());
                if (cuit.Length >= 11 && digitosArchivo.Contains(cuit, StringComparison.Ordinal))
                {
                    return true;
                }

                return ContieneTodas(p.Nombre, palabrasArchivo) || ContieneTodas(p.RazonSocial, palabrasArchivo);
            }).ToList();

            return candidatos.Count == 1
                ? new ProveedorDetectado(candidatos[0].Id, "por el nombre del archivo")
                : null;
        }

        private static bool ContieneTodas(string? nombre, HashSet<string> palabrasArchivo)
        {
            // Se ignoran las formas societarias para que «Ceras del Litoral S.A.» coincida con «Ceras_del_Litoral».
            var palabras = CoincidenciaInsumo.Palabras(nombre ?? string.Empty);
            palabras.ExceptWith(new[] { "sa", "srl", "sas", "s", "r", "l" });
            return palabras.Count > 0 && palabras.All(palabrasArchivo.Contains);
        }
    }
}
