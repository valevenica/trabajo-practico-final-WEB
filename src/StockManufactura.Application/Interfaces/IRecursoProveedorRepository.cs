using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using StockManufactura.Domain.Entities;

namespace StockManufactura.Application.Interfaces
{
    public interface IRecursoProveedorRepository : IRepository<RecursoProveedor>
    {
        Task<IReadOnlyList<RecursoProveedor>> ListByRecursoIdAsync(Guid recursoId);
        Task<RecursoProveedor?> GetPrioritarioAsync(Guid recursoId);
        Task<RecursoProveedor?> GetByProveedorAndCodigoAsync(Guid proveedorId, string codigo);

        /// <summary>Vínculos de cualquier proveedor que usan ese código para identificar a un insumo.</summary>
        Task<IReadOnlyList<RecursoProveedor>> ListByCodigoProveedorAsync(string codigo);
    }
}
