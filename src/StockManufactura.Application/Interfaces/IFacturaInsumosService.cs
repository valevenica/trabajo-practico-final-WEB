using System;
using System.Threading;
using System.Threading.Tasks;
using StockManufactura.Application.Resources;
using StockManufactura.Domain.Entities;

namespace StockManufactura.Application.Interfaces
{
    /// <summary>Acciones sobre los insumos que surgen al cargar la factura de un proveedor en un ingreso de stock.</summary>
    public interface IFacturaInsumosService
    {
        /// <summary>
        /// Crea un insumo nuevo para un renglón que no se encontró en el sistema, con el nombre y la unidad indicados y el
        /// precio unitario del renglón. Si se conoce el proveedor, lo vincula con el código del renglón (como prioritario,
        /// porque es su único proveedor), para que la próxima factura lo reconozca.
        /// </summary>
        Task<Recurso> CrearInsumoAsync(FacturaRenglon renglon, string nombre, string unidad, Guid? proveedorId, string usuario, CancellationToken cancellationToken = default);

        /// <summary>
        /// Guarda el código con el que el proveedor identifica al insumo, cuando el usuario asignó el renglón a mano y ese
        /// vínculo todavía no tenía código. No modifica precios ni el proveedor prioritario, y no pisa un código ya guardado
        /// ni uno que el proveedor usa para otro insumo. Devuelve <c>true</c> si guardó algo.
        /// </summary>
        Task<bool> RecordarCodigoProveedorAsync(Guid recursoId, Guid proveedorId, string codigo, decimal precio, CancellationToken cancellationToken = default);
    }
}
