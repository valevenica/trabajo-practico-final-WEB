#nullable enable

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using StockManufactura.Application.Resources;
using StockManufactura.Application.Services;
using StockManufactura.Domain.Entities;
using StockManufactura.Infrastructure.Db;
using StockManufactura.Infrastructure.Repositories;
using Xunit;

namespace StockManufactura.UnitTests;

/// <summary>
/// Ingreso de stock desde la factura de un proveedor: sugerencia del insumo por la descripción, alta de un insumo nuevo y
/// registro del código del proveedor cuando el usuario asigna el renglón a mano. También el reconocimiento del proveedor
/// de una lista de precios por sus códigos o por el nombre del archivo.
/// </summary>
public sealed class FacturaInsumosTests : IDisposable
{
    private static readonly Guid Cera = Guid.NewGuid(), Mecha = Guid.NewGuid(), Frasco = Guid.NewGuid(), Lavanda = Guid.NewGuid(), Naranja = Guid.NewGuid();

    private static readonly (Guid, string)[] Insumos =
    {
        (Cera, "Cera de soja natural"),
        (Mecha, "Mecha de algodón encerada"),
        (Frasco, "Frasco ámbar 220ml con tapa"),
        (Lavanda, "Aceite esencial de lavanda"),
        (Naranja, "Aceite esencial de naranja"),
    };

    private readonly string _carpeta = Path.Combine(Path.GetTempPath(), "factura-insumos-" + Guid.NewGuid().ToString("N"));

    public FacturaInsumosTests() => Directory.CreateDirectory(_carpeta);

    [Theory]
    [InlineData("Mecha de algodon encerada 15 cm")]   // sin tilde y con medidas de más
    [InlineData("MECHA ALGODÓN ENCERADA")]
    public void Sugerencia_ReconoceElInsumoAunqueCambienTildesYMayusculas(string descripcion)
        => Assert.Equal(Mecha, CoincidenciaInsumo.Sugerir(descripcion, Insumos));

    [Fact]
    public void Sugerencia_EntreDosParecidos_EligeElQueCoincideEnTodo()
        => Assert.Equal(Lavanda, CoincidenciaInsumo.Sugerir("Aceite esencial lavanda x 10 ml", Insumos));

    [Theory]
    [InlineData("Parafina en escamas")]    // insumo que no existe: se ofrece crearlo
    [InlineData("Flete y embalaje")]       // no es un insumo: queda sin ingresar
    [InlineData("Cera de abejas")]         // una sola palabra en común no alcanza
    [InlineData("Aceite esencial")]        // empate entre lavanda y naranja: decide el usuario
    public void Sugerencia_SinCoincidenciaClara_NoProponeNinguno(string descripcion)
        => Assert.Null(CoincidenciaInsumo.Sugerir(descripcion, Insumos));

    private static readonly Guid Litoral = Guid.NewGuid(), Aurora = Guid.NewGuid();

    private static readonly (Guid, string, string, string)[] Proveedores =
    {
        (Litoral, "Ceras del Litoral", "Ceras del Litoral S.A.", "30-70555444-1"),
        (Aurora, "Botanica Aurora", "Botanica Aurora SRL", "30-77999111-3"),
    };

    [Fact]
    public void Proveedor_SeReconocePorLosCodigosDelArchivo()
    {
        var detectado = DeteccionProveedor.Detectar("lista.xlsx", Proveedores,
            new[] { (Litoral, "CL-CERA-01"), (Litoral, "CL-MECHA-15"), (Aurora, "CL-CERA-01") });
        Assert.Equal(Litoral, detectado?.ProveedorId);
    }

    [Theory]
    [InlineData("1_Precios_Ceras_del_Litoral_alta.xlsx")]
    [InlineData("precios ceras litoral noviembre.xlsx")]
    [InlineData("lista-30705554441.xlsx")]   // CUIT en el nombre
    public void Proveedor_SinCodigosConocidos_SeReconocePorElNombreDelArchivo(string archivo)
        => Assert.Equal(Litoral, DeteccionProveedor.Detectar(archivo, Proveedores, Array.Empty<(Guid, string)>())?.ProveedorId);

    [Theory]
    [InlineData("precios.xlsx")]
    [InlineData("ceras_aurora.xlsx")]   // ningún proveedor tiene todas sus palabras en el nombre
    public void Proveedor_SinPistaClara_NoSeElige(string archivo)
        => Assert.Null(DeteccionProveedor.Detectar(archivo, Proveedores, Array.Empty<(Guid, string)>()));

    [Fact]
    public async Task InsumoNuevo_SeCreaConElPrecioDeLaFacturaYElCodigoDelProveedor_SinPisarUnCodigoExistente()
    {
        var options = await BaseAsync(out var proveedor, out var existente);
        using var context = new StockManufacturaDbContext(options);
        var service = Servicio(context);

        var renglon = new FacturaRenglon { Codigo = "PAR-1", Descripcion = "Parafina en escamas", Unidad = "kilogramos", PrecioUnitario = 9.5m };
        var creado = await service.CrearInsumoAsync(renglon, "Parafina en escamas", "kg", proveedor.Id, "test");

        using var verificacion = new StockManufacturaDbContext(options);
        var guardado = await verificacion.Recursos.AsNoTracking().SingleAsync(x => x.Id == creado.Id);
        Assert.Equal("PAR-1-2", guardado.Codigo);       // «PAR-1» ya era el código de otro insumo
        Assert.Equal(9.5m, guardado.Precio);
        Assert.Equal("kg", guardado.UnidadMedida);
        var vinculo = await verificacion.RecursoProveedores.AsNoTracking().SingleAsync(x => x.RecursoId == creado.Id);
        Assert.Equal(("PAR-1", true), (vinculo.CodigoProveedor, vinculo.EsPrioritario));
        Assert.Equal("Cera", (await verificacion.Recursos.AsNoTracking().SingleAsync(x => x.Id == existente.Id)).Nombre);
    }

    [Fact]
    public async Task AsignacionManual_GuardaElCodigoDelProveedorUnaSolaVez_SinCambiarPrecios()
    {
        var options = await BaseAsync(out var proveedor, out var existente);
        using (var context = new StockManufacturaDbContext(options))
        {
            var service = Servicio(context);
            Assert.True(await service.RecordarCodigoProveedorAsync(existente.Id, proveedor.Id, "CL-CERA-01", 13.2m));
            Assert.False(await service.RecordarCodigoProveedorAsync(existente.Id, proveedor.Id, "CL-CERA-01", 13.2m));
            Assert.False(await service.RecordarCodigoProveedorAsync(existente.Id, proveedor.Id, "OTRO-CODIGO", 13.2m));
        }

        using var verificacion = new StockManufacturaDbContext(options);
        var vinculos = await verificacion.RecursoProveedores.AsNoTracking().Where(x => x.RecursoId == existente.Id).ToListAsync();
        var vinculo = Assert.Single(vinculos);
        Assert.Equal(("CL-CERA-01", false), (vinculo.CodigoProveedor, vinculo.EsPrioritario));
        Assert.Equal(100m, (await verificacion.Recursos.AsNoTracking().SingleAsync(x => x.Id == existente.Id)).Precio);
    }

    private Task<DbContextOptions<StockManufacturaDbContext>> BaseAsync(out Proveedor proveedor, out Recurso existente)
    {
        var options = new DbContextOptionsBuilder<StockManufacturaDbContext>()
            .UseSqlite($"Data Source={Path.Combine(_carpeta, "base.db")};Pooling=False").Options;
        proveedor = new Proveedor { Nombre = "Ceras del Litoral", Cuit = "30-70555444-1", Activo = true };
        existente = new Recurso { Codigo = "PAR-1", Nombre = "Cera", UnidadMedida = "kg", Precio = 100m, Activo = true };
        using var setup = new StockManufacturaDbContext(options);
        setup.Database.Migrate();
        setup.Proveedores.Add(proveedor);
        setup.Recursos.Add(existente);
        setup.SaveChanges();
        return Task.FromResult(options);
    }

    private static FacturaInsumosService Servicio(StockManufacturaDbContext context)
    {
        var unitOfWork = new UnitOfWork(context);
        var pricing = new ResourcePricingService(new ProductCostService(unitOfWork), new AuditLogService(unitOfWork), unitOfWork);
        return new FacturaInsumosService(pricing, unitOfWork);
    }

    public void Dispose()
    {
        try { Directory.Delete(_carpeta, recursive: true); } catch (IOException) { }
    }
}
