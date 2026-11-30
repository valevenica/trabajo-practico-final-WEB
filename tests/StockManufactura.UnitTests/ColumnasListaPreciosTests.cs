#nullable enable

using System;
using System.Collections.Generic;
using StockManufactura.Application.Resources;
using Xunit;

namespace StockManufactura.UnitTests;

/// <summary>Reconocimiento de las columnas de código, precio y descripción en listas de precios con distintos formatos.</summary>
public class ColumnasListaPreciosTests
{
    private static IReadOnlyList<IReadOnlyList<string>> Hoja(params string[][] filas) => filas;

    [Fact]
    public void PlanillaDelSistema_CodigoYPrecioEnAyB()
    {
        var c = ColumnasListaPrecios.Detectar(Hoja(
            new[] { "Código de proveedor", "Precio" },
            new[] { "CL-CERA-01", "13.2" }));

        Assert.Equal((1, 1, 2, (int?)null), (c.FilaEncabezado, c.Codigo, c.Precio, c.Descripcion));
    }

    [Fact]
    public void ListaDelProveedor_ConTitulosArribaYColumnasEnOtroOrden()
    {
        var c = ColumnasListaPrecios.Detectar(Hoja(
            new[] { "Ceras del Litoral S.A. - Lista de precios noviembre 2026", "", "", "" },
            new[] { "", "", "", "" },
            new[] { "Descripción", "Cód. artículo", "Unidad", "Precio unitario" },
            new[] { "Cera de soja natural", "CL-CERA-01", "kg", "$ 13,20" }));

        Assert.Equal((3, 2, 4, (int?)1), (c.FilaEncabezado, c.Codigo, c.Precio, c.Descripcion));
        Assert.Contains("código B «Cód. artículo»", c.Resumen);
    }

    [Fact]
    public void ArticuloSinOtraColumnaDeCodigo_SeTomaComoCodigo()
    {
        var c = ColumnasListaPrecios.Detectar(Hoja(
            new[] { "Artículo", "Detalle", "Importe" },
            new[] { "10234", "Mecha de algodón encerada", "34,00" }));

        Assert.Equal((1, 3, (int?)2), (c.Codigo, c.Precio, c.Descripcion));
    }

    [Fact]
    public void CodigoDeBarras_NoSeConfundeConElCodigoDelProveedor()
    {
        var c = ColumnasListaPrecios.Detectar(Hoja(
            new[] { "Código de barras", "Código", "Descripción", "Precio" },
            new[] { "7790001112223", "CL-CERA-01", "Cera de soja natural", "13.2" }));

        Assert.Equal(2, c.Codigo);
    }

    [Fact]
    public void SinEncabezados_SeReconocenPorElContenido()
    {
        var c = ColumnasListaPrecios.Detectar(Hoja(
            new[] { "CL-CERA-01", "Cera de soja natural", "13,20" },
            new[] { "CL-MECHA-15", "Mecha de algodón encerada 15 cm", "34,00" },
            new[] { "CL-FRASCO-220", "Frasco ámbar 220ml con tapa", "205" }));

        Assert.Equal((0, 1, 3, (int?)2), (c.FilaEncabezado, c.Codigo, c.Precio, c.Descripcion));
    }

    [Fact]
    public void SinColumnaDePrecios_AvisaElMotivo()
    {
        var error = Assert.Throws<InvalidOperationException>(() => ColumnasListaPrecios.Detectar(Hoja(
            new[] { "Nombre", "Notas" },
            new[] { "Juan", "llamar el lunes" })));

        Assert.Contains("precios", error.Message);
    }
}
