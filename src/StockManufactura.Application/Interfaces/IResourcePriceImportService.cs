using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using StockManufactura.Application.Resources;

namespace StockManufactura.Application.Interfaces
{
    public interface IResourcePriceImportService
    {
        Task<IReadOnlyList<ResourcePriceImportRow>> ParsearAsync(Stream excelStream, Guid proveedorId, CancellationToken cancellationToken = default);

        /// <summary>Columnas de código, precio y descripción que se toman de la planilla, con una explicación para el usuario.</summary>
        Task<ColumnasListaPrecios> DetectarColumnasAsync(Stream excelStream, CancellationToken cancellationToken = default);

        /// <summary>Códigos de proveedor de la columna de código (sin el encabezado), para reconocer al proveedor antes de elegirlo.</summary>
        Task<IReadOnlyList<string>> LeerCodigosAsync(Stream excelStream, CancellationToken cancellationToken = default);
        Task<ResourcePriceImportResult> AplicarAsync(IReadOnlyList<ResourcePriceImportRow> filas, string usuario, CancellationToken cancellationToken = default);
    }
}
