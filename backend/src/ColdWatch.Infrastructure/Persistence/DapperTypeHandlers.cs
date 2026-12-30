using System.Data;
using Dapper;

namespace ColdWatch.Infrastructure.Persistence;

/// <summary>Dapper cannot map DateOnly out of the box. Register once at startup.</summary>
public class DateOnlyTypeHandler : SqlMapper.TypeHandler<DateOnly>
{
    public override void SetValue(IDbDataParameter p, DateOnly v) { p.DbType = DbType.Date; p.Value = v.ToDateTime(TimeOnly.MinValue); }
    public override DateOnly Parse(object v) => v switch { DateTime d => DateOnly.FromDateTime(d), DateOnly d => d, _ => DateOnly.Parse(v.ToString()!) };
}

/// <summary>
/// Npgsql only accepts DateTimeOffset with offset 0 for timestamptz and hands back DateTime (UTC) on read.
/// This handler converts both ways so API callers may send "+05:00" safely.
/// </summary>
public class DateTimeOffsetTypeHandler : SqlMapper.TypeHandler<DateTimeOffset>
{
    public override void SetValue(IDbDataParameter p, DateTimeOffset v) { p.Value = v.UtcDateTime; }
    public override DateTimeOffset Parse(object v) => v switch
    {
        DateTimeOffset o => o,
        DateTime d => new DateTimeOffset(DateTime.SpecifyKind(d, DateTimeKind.Utc)),
        _ => DateTimeOffset.Parse(v.ToString()!)
    };
}
