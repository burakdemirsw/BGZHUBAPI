#nullable enable

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.DatabaseSchema;
using Application.Services;
using Microsoft.EntityFrameworkCore;
using Persistance.Context;

namespace Persistance.Concretes.Services
{
    /// <summary>
    /// Veritabanı şemasını SQL Server kataloğundan (sys.*) okur. EF modeli yerine katalog okunur: tablolar birden çok
    /// DbContext'e dağılmıştır, kodda karşılığı olmayan tablolar da görünmelidir. Tablo verisine dokunmaz.
    /// </summary>
    public class DatabaseSchemaService : IDatabaseSchemaService
    {
        private const string DefaultSchema = "dbo";

        private const string ColumnsSql = """
            SELECT s.name AS SchemaName, t.name AS TableName, c.name AS ColumnName, ty.name AS TypeName,
                   c.max_length AS MaxLength, c.precision AS NumericPrecision, c.scale AS NumericScale,
                   c.is_nullable AS IsNullable, c.is_identity AS IsIdentity,
                   CAST(CASE WHEN pk.column_id IS NULL THEN 0 ELSE 1 END AS bit) AS IsPrimaryKey,
                   dc.definition AS DefaultValue
            FROM sys.tables t
            INNER JOIN sys.schemas s ON s.schema_id = t.schema_id
            INNER JOIN sys.columns c ON c.object_id = t.object_id
            INNER JOIN sys.types ty ON ty.user_type_id = c.user_type_id
            LEFT JOIN sys.default_constraints dc ON dc.object_id = c.default_object_id
            LEFT JOIN (
                SELECT ic.object_id, ic.column_id
                FROM sys.indexes i
                INNER JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
                WHERE i.is_primary_key = 1
            ) pk ON pk.object_id = c.object_id AND pk.column_id = c.column_id
            WHERE t.is_ms_shipped = 0
            ORDER BY s.name, t.name, c.column_id
            """;

        private const string RelationsSql = """
            SELECT fk.name AS Name, fs.name AS FromSchema, ft.name AS FromTable, fc.name AS FromColumn,
                   ts.name AS ToSchema, tt.name AS ToTable, tc.name AS ToColumn,
                   fk.delete_referential_action_desc AS DeleteRule
            FROM sys.foreign_keys fk
            INNER JOIN sys.foreign_key_columns fkc ON fkc.constraint_object_id = fk.object_id
            INNER JOIN sys.tables ft ON ft.object_id = fkc.parent_object_id
            INNER JOIN sys.schemas fs ON fs.schema_id = ft.schema_id
            INNER JOIN sys.columns fc ON fc.object_id = fkc.parent_object_id AND fc.column_id = fkc.parent_column_id
            INNER JOIN sys.tables tt ON tt.object_id = fkc.referenced_object_id
            INNER JOIN sys.schemas ts ON ts.schema_id = tt.schema_id
            INNER JOIN sys.columns tc ON tc.object_id = fkc.referenced_object_id AND tc.column_id = fkc.referenced_column_id
            WHERE ft.is_ms_shipped = 0
            ORDER BY fs.name, ft.name, fk.name, fkc.constraint_column_id
            """;

        private readonly AIMessageDbContext _context;

        public DatabaseSchemaService(AIMessageDbContext context)
        {
            _context = context;
        }

        /// <inheritdoc />
        public async Task<DatabaseSchemaResponse> GetAsync(CancellationToken cancellationToken = default)
        {
            List<ColumnRow> columns = await _context.Database.SqlQueryRaw<ColumnRow>(ColumnsSql).ToListAsync(cancellationToken);
            List<RelationRow> relations = await _context.Database.SqlQueryRaw<RelationRow>(RelationsSql).ToListAsync(cancellationToken);

            List<DatabaseTableResponse> tables = columns
                .GroupBy(column => (column.SchemaName, column.TableName))
                .Select(table => new DatabaseTableResponse(
                    ToDisplayName(table.Key.SchemaName, table.Key.TableName),
                    DatabaseSchemaGroups.Resolve(table.Key.TableName),
                    table.Select(MapToResponse).ToList()))
                .ToList();

            return new DatabaseSchemaResponse(
                DatabaseSchemaGroups.ToResponses(tables.Select(table => table.GroupCode).ToHashSet()),
                tables,
                relations
                    .GroupBy(relation => (relation.FromSchema, relation.FromTable, relation.Name))
                    .Select(MapToResponse)
                    .ToList());
        }

        private static DatabaseColumnResponse MapToResponse(ColumnRow column) => new(
            column.ColumnName,
            FormatDataType(column),
            column.IsNullable,
            column.IsPrimaryKey,
            column.IsIdentity,
            column.DefaultValue);

        // Birden çok kolonlu anahtar katalogda kolon başına satırdır; tek ilişkide toplanır
        private static DatabaseRelationResponse MapToResponse(IGrouping<(string FromSchema, string FromTable, string Name), RelationRow> relation)
        {
            RelationRow first = relation.First();
            return new DatabaseRelationResponse(
                first.Name,
                ToDisplayName(first.FromSchema, first.FromTable),
                relation.Select(row => row.FromColumn).ToList(),
                ToDisplayName(first.ToSchema, first.ToTable),
                relation.Select(row => row.ToColumn).ToList(),
                first.DeleteRule);
        }

        private static string ToDisplayName(string schemaName, string tableName) =>
            schemaName == DefaultSchema ? tableName : $"{schemaName}.{tableName}";

        private static string FormatDataType(ColumnRow column) => column.TypeName switch
        {
            // Unicode tiplerde katalog bayt sayısını tutar, karakter sayısı yarısıdır
            "nvarchar" or "nchar" => $"{column.TypeName}({FormatLength(column.MaxLength, 2)})",
            "varchar" or "char" or "varbinary" or "binary" => $"{column.TypeName}({FormatLength(column.MaxLength, 1)})",
            "decimal" or "numeric" => $"{column.TypeName}({column.NumericPrecision},{column.NumericScale})",
            "datetime2" or "datetimeoffset" or "time" => $"{column.TypeName}({column.NumericScale})",
            _ => column.TypeName
        };

        private static string FormatLength(short maxLength, int bytesPerCharacter) =>
            maxLength == -1 ? "max" : (maxLength / bytesPerCharacter).ToString();

        private sealed class ColumnRow
        {
            public string SchemaName { get; set; } = string.Empty;
            public string TableName { get; set; } = string.Empty;
            public string ColumnName { get; set; } = string.Empty;
            public string TypeName { get; set; } = string.Empty;
            public short MaxLength { get; set; }
            public byte NumericPrecision { get; set; }
            public byte NumericScale { get; set; }
            public bool IsNullable { get; set; }
            public bool IsIdentity { get; set; }
            public bool IsPrimaryKey { get; set; }
            public string? DefaultValue { get; set; }
        }

        private sealed class RelationRow
        {
            public string Name { get; set; } = string.Empty;
            public string FromSchema { get; set; } = string.Empty;
            public string FromTable { get; set; } = string.Empty;
            public string FromColumn { get; set; } = string.Empty;
            public string ToSchema { get; set; } = string.Empty;
            public string ToTable { get; set; } = string.Empty;
            public string ToColumn { get; set; } = string.Empty;
            public string DeleteRule { get; set; } = string.Empty;
        }
    }
}
