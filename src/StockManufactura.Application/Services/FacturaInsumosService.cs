using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using StockManufactura.Application.Interfaces;
using StockManufactura.Application.Resources;
using StockManufactura.Domain.Entities;

namespace StockManufactura.Application.Services
{
    public sealed class FacturaInsumosService : IFacturaInsumosService
    {
        private readonly IResourcePricingService _pricing;
        private readonly IUnitOfWork _unitOfWork;

        public FacturaInsumosService(IResourcePricingService pricing, IUnitOfWork unitOfWork)
        {
            _pricing = pricing;
            _unitOfWork = unitOfWork;
        }

        public async Task<Recurso> CrearInsumoAsync(FacturaRenglon renglon, string nombre, string unidad, Guid? proveedorId, string usuario, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(renglon);
            nombre = (nombre ?? string.Empty).Trim();
            if (nombre.Length == 0)
            {
                throw new InvalidOperationException("Indicá el nombre del insumo nuevo.");
            }

            if (renglon.PrecioUnitario < 0)
            {
                throw new InvalidOperationException($"El precio del renglón «{renglon.Descripcion}» no es válido.");
            }

            // El alta por código actualiza un insumo existente con ese código: se elige uno libre para no pisar ninguno.
            var codigo = await CodigoLibreAsync(renglon.Codigo);
            var recurso = await _pricing.UpsertResourceAsync(new ResourceUpsertRequest
            {
                Codigo = codigo,
                Nombre = nombre,
                UnidadMedida = string.IsNullOrWhiteSpace(unidad) ? "unidades" : unidad.Trim(),
                Precio = renglon.PrecioUnitario,
                Moneda = Moneda.ARS,
                ProveedorHabitualId = proveedorId,
                MotivoCambio = "Alta desde la factura de un proveedor",
                Activo = true,
                Usuario = usuario
            }, cancellationToken);

            if (proveedorId is { } pid)
            {
                await _unitOfWork.RecursoProveedores.AddAsync(new RecursoProveedor
                {
                    RecursoId = recurso.Id,
                    ProveedorId = pid,
                    Precio = renglon.PrecioUnitario,
                    EsPrioritario = true,
                    CodigoProveedor = renglon.Codigo.Trim()
                });
                await _unitOfWork.SaveChangesAsync();
            }

            return recurso;
        }

        public async Task<bool> RecordarCodigoProveedorAsync(Guid recursoId, Guid proveedorId, string codigo, decimal precio, CancellationToken cancellationToken = default)
        {
            codigo = (codigo ?? string.Empty).Trim();
            if (codigo.Length == 0)
            {
                return false;
            }

            // El proveedor ya usa ese código (para este insumo o para otro): no hay nada que recordar ni que pisar.
            if (await _unitOfWork.RecursoProveedores.GetByProveedorAndCodigoAsync(proveedorId, codigo) is not null)
            {
                return false;
            }

            var vinculo = (await _unitOfWork.RecursoProveedores.ListByRecursoIdAsync(recursoId)).FirstOrDefault(x => x.ProveedorId == proveedorId);
            if (vinculo is not null)
            {
                if (!string.IsNullOrWhiteSpace(vinculo.CodigoProveedor))
                {
                    return false;
                }

                vinculo.CodigoProveedor = codigo;
                _unitOfWork.RecursoProveedores.Update(vinculo);
            }
            else
            {
                // Vínculo nuevo solo como referencia del código: no pasa a ser prioritario ni cambia el precio del insumo.
                await _unitOfWork.RecursoProveedores.AddAsync(new RecursoProveedor
                {
                    RecursoId = recursoId,
                    ProveedorId = proveedorId,
                    Precio = Math.Max(0, precio),
                    EsPrioritario = false,
                    CodigoProveedor = codigo
                });
            }

            await _unitOfWork.SaveChangesAsync();
            return true;
        }

        private async Task<string> CodigoLibreAsync(string codigoFactura)
        {
            var codigoBase = string.IsNullOrWhiteSpace(codigoFactura) ? "INS-FAC" : codigoFactura.Trim().ToUpperInvariant();
            if (await _unitOfWork.Recursos.GetByCodigoAsync(codigoBase) is null)
            {
                return codigoBase;
            }

            for (var i = 2; ; i++)
            {
                var candidato = $"{codigoBase}-{i}";
                if (await _unitOfWork.Recursos.GetByCodigoAsync(candidato) is null)
                {
                    return candidato;
                }
            }
        }
    }
}
