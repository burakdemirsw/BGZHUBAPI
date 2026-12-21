"""CreateWmsDatabase.sql'den entity ve EF konfigurasyon siniflarini uretir.

Kullanim (proje kokunden): python Infrastructure/Persistance/Migrations/Wms/generate-entities.py

Uretilenler (her calistirmada tamamen yeniden yazilir, elle duzenlemeyin):
  Core/Wms.Domain/Entities/*.cs
  Infrastructure/Wms.Persistance/Context/Configurations/*.cs
"""
import io
import os
import re

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..', '..'))
SQL = os.path.join(ROOT, 'Infrastructure', 'Persistance', 'Migrations', 'Wms', 'CreateWmsDatabase.sql')
ENTITY_DIR = os.path.join(ROOT, 'Core', 'Wms.Domain', 'Entities')
CONFIG_DIR = os.path.join(ROOT, 'Infrastructure', 'Wms.Persistance', 'Context', 'Configurations')

AUDIT = {'CreatedUserId', 'CreatedDate', 'LastUpdatedUserId', 'UpdatedDate'}

# Musterinin actigi belgeler: oturum kullanicisi yoktur, tabloda audit kullanici kolonu bulunmaz.
# WmsBaseEntity'den gelen kullanici alanlari bu tablolarda EF tarafindan yok sayilir.
NO_AUDIT_USER = {'WmsReturnClaim', 'WmsReturnClaimLine', 'WmsReturnClaimCargo'}

IRREGULAR = {
    'WmsShelves': 'WmsShelf',
    # Tanim tablosu WmsItemAttribute ile cakismasin diye: bu tablo urun-oznitelik bagidir.
    'WmsItemAttributes': 'WmsItemAttributeAssignment',
    # Ayni sebeple: tanim tablosu WmsCurrAccAttribute (Nebim cdCurrAccAttribute), bu tablo cari-oznitelik bagidir.
    'WmsCurrAccAttributes': 'WmsCurrAccAttributeAssignment',
    'WmsPivotingShelves': 'WmsPivotingShelf',
    'WmsIntegrationInbox': 'WmsIntegrationInbox',
    'WmsStock': 'WmsStock',
    'WmsShelfStock': 'WmsShelfStock',
    # 'Status' tekil adin kendisidir; sondaki 's' atilirsa 'Statu' olur.
    'WmsOrderStatus': 'WmsOrderStatus',
    'WmsReturnClaimStatus': 'WmsReturnClaimStatus',
}


def singular(name):
    if name in IRREGULAR:
        return IRREGULAR[name]
    if name.endswith('ies'):
        return name[:-3] + 'y'
    if name.endswith('sses') or name.endswith('xes') or name.endswith('ches') or name.endswith('shes'):
        return name[:-2]
    if name.endswith('s') and not name.endswith('ss'):
        return name[:-1]
    return name


def clr_type(sqltype, nullable):
    t = sqltype.upper()
    if t.startswith('UNIQUEIDENTIFIER'):
        base = 'Guid'
    elif t.startswith('NVARCHAR') or t.startswith('VARCHAR') or t.startswith('CHAR') or t.startswith('NCHAR'):
        return 'string?' if nullable else 'string'
    elif t.startswith('DATETIME'):
        base = 'DateTime'
    elif t == 'DATE':
        base = 'DateOnly'
    elif t == 'TIME':
        base = 'TimeOnly'
    elif t == 'INT':
        base = 'int'
    elif t == 'BIGINT':
        base = 'long'
    elif t == 'TINYINT':
        base = 'byte'
    elif t == 'SMALLINT':
        base = 'short'
    elif t == 'BIT':
        base = 'bool'
    elif t.startswith('DECIMAL') or t.startswith('NUMERIC') or t == 'MONEY':
        base = 'decimal'
    elif t == 'ROWVERSION':
        return 'byte[]'
    elif t.startswith('VARBINARY'):
        return 'byte[]?' if nullable else 'byte[]'
    else:
        raise ValueError('bilinmeyen tip: ' + sqltype)
    return base + '?' if nullable else base


def max_len(sqltype):
    m = re.match(r'N?(?:VAR)?CHAR\((\d+|MAX)\)', sqltype.upper())
    if not m:
        return None
    return None if m.group(1) == 'MAX' else int(m.group(1))


# ── SQL'i ayristir ──────────────────────────────────────────────────────────
lines = io.open(SQL, encoding='utf-8-sig').read().split('\n')
tables = []
i = 0
while i < len(lines):
    m = re.match(r'^\s*CREATE TABLE dbo\.(\w+)\s*$', lines[i])
    if not m:
        i += 1
        continue
    j = i + 1
    while not re.match(r'^\s*\);\s*$', lines[j]):
        j += 1
    table = m.group(1)
    cols, uniques, pk, computed = [], [], None, {}

    for ln in lines[i + 1:j]:
        raw = ln.split('--')[0].rstrip().rstrip(',')
        s = raw.strip()
        if not s:
            continue

        cm = re.match(r'^(\w+)\s+AS\s+\((.+)\)\s+PERSISTED$', s)
        if cm:
            computed[cm.group(1)] = cm.group(2)
            cols.append({'name': cm.group(1), 'type': 'NVARCHAR(200)', 'nullable': True, 'computed': True})
            continue

        if s.startswith('CONSTRAINT'):
            um = re.match(r'^CONSTRAINT \w+ UNIQUE \(([^)]+)\)$', s)
            if um:
                uniques.append([c.strip() for c in um.group(1).split(',')])
            continue

        # Tip adinda rakam olabilir (DATETIME2); [A-Za-z]+ bu kolonlari sessizce atliyordu.
        dm = re.match(r'^(\w+)\s+([A-Za-z0-9]+(?:\([\w,\s]+\))?)\s+(NOT NULL|NULL)\b(.*)$', s)
        if not dm:
            continue
        name, sqltype, nullability, rest = dm.groups()
        if 'PRIMARY KEY' in rest:
            pk = name
        cols.append({'name': name, 'type': sqltype, 'nullable': nullability == 'NULL', 'computed': False})

    tables.append({'table': table, 'cls': singular(table), 'cols': cols,
                   'pk': pk or 'Id', 'uniques': uniques, 'computed': computed})
    i = j + 1

# Sinif adi cakismasi sessizce dosya ezerdi; erken hata ver.
seen = {}
for t in tables:
    if t['cls'] in seen:
        raise SystemExit('Sinif adi cakismasi: %s <- %s, %s (IRREGULAR sozlugune ekleyin)'
                         % (t['cls'], seen[t['cls']], t['table']))
    seen[t['cls']] = t['table']

# ── uret ────────────────────────────────────────────────────────────────────
# Yalnizca bu script'in urettigi dosyalar silinir; el yazimi alt klasorlere (Common, ReadOnly) dokunulmaz.
for d in (ENTITY_DIR, CONFIG_DIR):
    os.makedirs(d, exist_ok=True)
    for f in os.listdir(d):
        path = os.path.join(d, f)
        if os.path.isfile(path) and f.endswith('.cs'):
            os.remove(path)

HEADER = ('// <auto-generated>\n'
          '// Bu dosya CreateWmsDatabase.sql\'den uretilmistir: Migrations/Wms/generate-entities.py\n'
          '// Elle duzenlemeyin; sema degisince script\'i yeniden calistirin.\n'
          '// </auto-generated>\n')

for t in tables:
    props = []
    for c in t['cols']:
        if c['name'] in AUDIT or c['name'] == t['pk']:
            continue
        cs = clr_type(c['type'], c['nullable'])
        init = ' = string.Empty;' if cs == 'string' else (' = Array.Empty<byte>();' if cs == 'byte[]' else '')
        props.append('        public %s %s { get; set; }%s' % (cs, c['name'], init))

    io.open(os.path.join(ENTITY_DIR, t['cls'] + '.cs'), 'w', encoding='utf-8', newline='\r\n').write(
        HEADER + """using System;
using Wms.Domain.Entities.Common;

namespace Wms.Domain.Entities
{
    /// <summary>dbo.%s</summary>
    public class %s : WmsBaseEntity
    {
%s
    }
}
""" % (t['table'], t['cls'], '\n'.join(props)))

    cfg = ['            builder.ToTable("%s", "dbo");' % t['table'],
           '            builder.HasKey(e => e.Id);']
    if t['cls'] in NO_AUDIT_USER:
        cfg.append('            builder.Ignore(e => e.CreatedUserId);')
        cfg.append('            builder.Ignore(e => e.LastUpdatedUserId);')
    if t['pk'] != 'Id':
        cfg.append('            builder.Property(e => e.Id).HasColumnName("%s");' % t['pk'])

    for c in t['cols']:
        if c['name'] == t['pk'] or c['name'] in ('CreatedDate', 'UpdatedDate'):
            continue
        parts = []
        if c['type'].upper() == 'ROWVERSION':
            cfg.append('            builder.Property(e => e.%s).IsRowVersion();' % c['name'])
            continue
        if c['computed']:
            parts.append('.HasComputedColumnSql("%s", stored: true)' % t['computed'][c['name']].replace('"', '\\"'))
        else:
            ml = max_len(c['type'])
            if ml:
                parts.append('.HasMaxLength(%d)' % ml)
            if c['type'].upper() == 'MONEY':
                parts.append('.HasColumnType("money")')
            elif c['type'].upper().startswith('DECIMAL') or c['type'].upper().startswith('NUMERIC'):
                parts.append('.HasColumnType("%s")' % c['type'].lower().replace(' ', ''))
            elif c['type'].upper() == 'DATETIME':
                parts.append('.HasColumnType("datetime")')
            elif c['type'].upper().startswith('CHAR('):
                parts.append('.IsFixedLength().IsUnicode(false)')
            if not c['nullable']:
                parts.append('.IsRequired()')
        if parts:
            cfg.append('            builder.Property(e => e.%s)%s;' % (c['name'], ''.join(parts)))

    for u in t['uniques']:
        keys = ', '.join('e.' + c for c in u)
        sel = ('e => new { %s }' % keys) if len(u) > 1 else ('e => %s' % keys)
        cfg.append('            builder.HasIndex(%s).IsUnique();' % sel)

    io.open(os.path.join(CONFIG_DIR, t['cls'] + 'Configuration.cs'), 'w', encoding='utf-8', newline='\r\n').write(
        HEADER + """using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wms.Domain.Entities;

namespace Wms.Persistance.Context.Configurations
{
    public sealed class %sConfiguration : IEntityTypeConfiguration<%s>
    {
        public void Configure(EntityTypeBuilder<%s> builder)
        {
%s
        }
    }
}
""" % (t['cls'], t['cls'], t['cls'], '\n'.join(cfg)))

print('%d entity + %d konfigurasyon uretildi' % (len(tables), len(tables)))
print('PK kolonu Id olmayanlar: %s' % ', '.join(
    '%s(%s)' % (t['cls'], t['pk']) for t in tables if t['pk'] != 'Id'))
