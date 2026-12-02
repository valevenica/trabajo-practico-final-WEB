#nullable enable

using System;
using System.Threading.Tasks;
using StockManufactura.Application.Monetary;
using StockManufactura.Application.Reports;
using StockManufactura.Application.Services;
using StockManufactura.Domain.Entities;
using StockManufactura.UnitTests.TestDoubles;
using Xunit;

namespace StockManufactura.UnitTests;

/// <summary>
/// Pedidos finalizados y en curso en el tablero de inteligencia de negocio y en el panel principal: los dos tienen que
/// contar lo mismo, y el mes de cada fecha se decide en hora local.
/// </summary>
public class OrdenesEnIndicadoresTests
{
    [Fact]
    public async Task Tablero_CuentaFinalizadasDelPeriodoYEnCursoComoElPanel()
    {
        var unitOfWork = UnaOrdenDeCadaEstado();
        var hoy = DateTime.Now;

        var reporte = await Tablero(unitOfWork).GetReportAsync(hoy.Year, hoy.Month);
        var panel = await Panel(unitOfWork).GetSnapshotAsync(hoy.Year, hoy.Month);

        Assert.Equal(1, reporte.OrdenesFinalizadas);
        Assert.Equal((1, 2, 3), (reporte.OrdenesEnProceso, reporte.OrdenesEnEspera, reporte.OrdenesEnCurso));
        Assert.Equal(panel.FinishedOrdersInPeriodCount, reporte.OrdenesFinalizadas);
        Assert.Equal(panel.OpenOrdersCount, reporte.OrdenesEnCurso);
        Assert.True(reporte.ProduccionValorizada > 0);
    }

    [Fact]
    public async Task Tablero_EnOtroMes_NoCuentaLaFinalizadaPeroSiLasEnCurso()
    {
        var unitOfWork = UnaOrdenDeCadaEstado();
        var mesAnterior = DateTime.Now.AddMonths(-1);

        var reporte = await Tablero(unitOfWork).GetReportAsync(mesAnterior.Year, mesAnterior.Month);
        var historico = await Tablero(unitOfWork).GetReportAsync(null, null);

        Assert.Equal((0, 3), (reporte.OrdenesFinalizadas, reporte.OrdenesEnCurso));
        Assert.Equal((1, 3), (historico.OrdenesFinalizadas, historico.OrdenesEnCurso));
    }

    [Fact]
    public void Periodo_UsaElMesDeLaHoraLocal_AunqueLaFechaVengaSinZona()
    {
        // 1 de noviembre a la 1 de la mañana UTC: en la Argentina (UTC-3) todavía es 31 de octubre.
        var utc = new DateTime(2026, 11, 1, 1, 0, 0, DateTimeKind.Utc);
        var local = utc.ToLocalTime();

        Assert.True(PeriodoMensual.Contiene(utc, local.Year, local.Month));
        // Las fechas que vuelven de la base no traen la zona: se interpretan como UTC.
        Assert.True(PeriodoMensual.Contiene(DateTime.SpecifyKind(utc, DateTimeKind.Unspecified), local.Year, local.Month));
        Assert.True(PeriodoMensual.Contiene(utc, null, null));
    }

    [Fact]
    public async Task EvolucionDelCosto_UnMesSinRecalculosConservaElCostoAnterior()
    {
        var unitOfWork = new FakeUnitOfWork();
        var haceDosMeses = DateTime.Now.AddMonths(-2);
        var fecha = new DateTime(haceDosMeses.Year, haceDosMeses.Month, 15, 12, 0, 0, DateTimeKind.Local).ToUniversalTime();
        unitOfWork.ProductCostHistoryFake.Seed(
            new ProductCostHistory { ProductId = Guid.NewGuid(), Fecha = fecha, CostoNuevo = 100m },
            new ProductCostHistory { ProductId = Guid.NewGuid(), Fecha = fecha, CostoNuevo = 300m });

        var evolucion = (await Tablero(unitOfWork).GetReportAsync(null, null)).EvolucionCosto;

        // Los meses previos al primer recálculo no se muestran; desde ahí, el promedio vigente se mantiene (200), no cae a 0.
        Assert.Equal(3, evolucion.Count);
        Assert.All(evolucion, punto => Assert.Equal("$ 200,00", punto.ValorFormateado));
    }

    private static FakeUnitOfWork UnaOrdenDeCadaEstado()
    {
        var producto = new Producto { Codigo = "VELA", Nombre = "Vela", Activo = true, PrecioSugeridoActual = 100m };
        var unitOfWork = new FakeUnitOfWork();
        unitOfWork.ProductosFake.Seed(producto);

        var finalizada = new OrdenProduccion("OP-FIN", producto.Id, 2m, string.Empty);
        finalizada.Planificar();
        finalizada.MarcarEnProgreso();
        finalizada.Completar();
        var enProceso = new OrdenProduccion("OP-PRO", producto.Id, 1m, string.Empty);
        enProceso.Planificar();
        enProceso.MarcarEnProgreso();
        var planificada = new OrdenProduccion("OP-PLA", producto.Id, 1m, string.Empty);
        planificada.Planificar();
        var borrador = new OrdenProduccion("OP-BOR", producto.Id, 1m, string.Empty);
        var cancelada = new OrdenProduccion("OP-CAN", producto.Id, 1m, string.Empty);
        cancelada.Cancelar("prueba");

        unitOfWork.OrdenesProduccionFake.Seed(finalizada, enProceso, planificada, borrador, cancelada);
        return unitOfWork;
    }

    private static BusinessIntelligenceService Tablero(FakeUnitOfWork unitOfWork)
        => new(unitOfWork, Monetario(), new FakeShortageService(null));

    private static SystemStatusService Panel(FakeUnitOfWork unitOfWork)
        => new(unitOfWork, Monetario(), new FakeBackupService(new BackupRecord(), new BackupSettings()), new FakeShortageService(), new FakeCloudBackupSyncService());

    private static FakeMonetaryConfigurationService Monetario() => new(new MonetaryConfigurationState
    {
        CurrentRate = 1_000m,
        LastUpdate = DateTime.UtcNow,
        Source = "DolarHoy"
    });
}
