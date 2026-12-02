using System;

namespace StockManufactura.Application.Reports
{
    /// <summary>
    /// Criterio único para ubicar una fecha en un mes. Las fechas se guardan en UTC, pero el mes se decide en la hora local
    /// del servidor: un pedido finalizado el 30 a las 22 h pertenece a ese mes y no al siguiente. Lo usan el panel principal y
    /// el tablero de inteligencia de negocio, para que ambos cuenten lo mismo.
    /// </summary>
    public static class PeriodoMensual
    {
        /// <summary>Hora local de una fecha guardada en UTC (las que vuelven de la base no traen la zona: se toman como UTC).</summary>
        public static DateTime Local(DateTime fechaUtc) => fechaUtc.Kind == DateTimeKind.Local
            ? fechaUtc
            : DateTime.SpecifyKind(fechaUtc, DateTimeKind.Utc).ToLocalTime();

        /// <summary>Verdadero si la fecha cae en el mes indicado; sin año o mes (histórico completo), siempre verdadero.</summary>
        public static bool Contiene(DateTime fechaUtc, int? year, int? month)
        {
            if (year is null || month is null)
            {
                return true;
            }

            var local = Local(fechaUtc);
            return local.Year == year.Value && local.Month == month.Value;
        }
    }
}
