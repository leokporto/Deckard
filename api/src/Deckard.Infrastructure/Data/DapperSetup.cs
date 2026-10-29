using System.Data;
using Dapper;

namespace Deckard.Infrastructure.Data;

public static class DapperSetup
{
    private static readonly Lock Gate = new();
    private static bool configured;

    public static void Configure()
    {
        lock (Gate)
        {
            if (configured)
            {
                return;
            }

            DefaultTypeMap.MatchNamesWithUnderscores = true;
            SqlMapper.AddTypeHandler(new DateOnlyHandler());
            configured = true;
        }
    }

    /// <summary>
    /// Dapper 2.1 has no built-in DateOnly parameter support (research R3 fallback).
    /// </summary>
    private sealed class DateOnlyHandler : SqlMapper.TypeHandler<DateOnly>
    {
        public override void SetValue(IDbDataParameter parameter, DateOnly value)
        {
            parameter.DbType = DbType.Date;
            parameter.Value = value.ToDateTime(TimeOnly.MinValue);
        }

        public override DateOnly Parse(object value) => value switch
        {
            DateOnly date => date,
            DateTime dateTime => DateOnly.FromDateTime(dateTime),
            _ => throw new InvalidOperationException($"Cannot convert {value.GetType().Name} to DateOnly."),
        };
    }
}
