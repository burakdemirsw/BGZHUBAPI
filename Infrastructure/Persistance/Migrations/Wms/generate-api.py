"""Uretilmis WMS entity'lerinden DTO + repository + service + controller + DI kaydi uretir.

Kullanim (proje kokunden):
  python Infrastructure/Persistance/Migrations/Wms/generate-entities.py
  python Infrastructure/Persistance/Migrations/Wms/generate-api.py

MANUAL kumesindeki entity'ler atlanir: o tablolar icin el yazimi servis/controller vardir
(is mantigi eklenmis olanlar). Bir tabloyu ozellestirmek icin adini MANUAL'e ekleyip
uretilen dosyalarini elle tasiyin.
"""
import io
import os
import re

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..', '..'))
ENTITY_DIR = os.path.join(ROOT, 'Core', 'Wms.Domain', 'Entities')

OUT = {
    'dto': os.path.join(ROOT, 'Core', 'Wms.Application', 'DTOs', 'Generated'),
    'irepo': os.path.join(ROOT, 'Core', 'Wms.Application', 'Repositories', 'Generated'),
    'isvc': os.path.join(ROOT, 'Core', 'Wms.Application', 'Services', 'Generated'),
    'repo': os.path.join(ROOT, 'Infrastructure', 'Wms.Persistance', 'Concretes', 'Repositories', 'Generated'),
    'svc': os.path.join(ROOT, 'Infrastructure', 'Wms.Persistance', 'Concretes', 'Services', 'Generated'),
    'ctrl': os.path.join(ROOT, 'Presentation', 'Api', 'Controllers', 'Wms', 'Generated'),
}

# El yazimi servis/controller'i olanlar; bunlar uretilmez.
MANUAL = {'WmsWarehouse', 'WmsOrderImportSetting', 'WmsOperationLog', 'WmsCompanySetting',
          'WmsReturnClaimOrderStatusSetting', 'WmsReturnClaimPolicy', 'WmsReturnClaimAutoApprovalRule',
          'WmsReturnClaimPhoto', 'WmsOrderTrackingPromotion', 'WmsOrderShipment', 'WmsReturnClaimExcludedProduct',
          # Iade talebi numarasinin sayaci: yalniz WmsReturnClaimService ilerletir, ucu yoktur.
          'WmsReturnClaimSequence',
          # Benzer urunler ve tipleri: urun kartinin uclarindan (WmsItemCardController / WmsItemDefinitionsController) yazilir.
          'WmsItemSimilarity', 'WmsItemSimilarityType',
          # Tekstil bakim (yikama talimati): semboller Nebim'den gelen ortak tanimdir, urunun talimati urun kartinin ucundan
          # (WmsItemCardController) yazilir; hazir talimatlarin henuz ekrani yoktur.
          'WmsTextileCareSymbolGr', 'WmsTextileCareSymbolGrDesc', 'WmsTextileCareSymbol', 'WmsTextileCareSymbolDesc',
          'WmsItemTextileCareTemplate', 'WmsItemTextileCareTemplateDesc', 'WmsItemTextileCareTemplateSymbol',
          'WmsItemTextileCareSymbol',
          # Tanim adlari (2026-12-21): adi ana tablodan Desc tablosuna tasinan tanimlarin ad tablolari. Ad ana kaydin ucundan
          # (DESCRIBED, IWmsDescriptionService) yazilir; ayri ucu yoktur.
          'WmsOfficeDesc', 'WmsWarehouseDesc', 'WmsItemTypeDesc', 'WmsItemBarcodeTypeDesc', 'WmsCommunicationTypeDesc',
          'WmsPaymentTypeDesc', 'WmsCreditCardPaymentTypeDesc', 'WmsCashTransTypeDesc', 'WmsBankTransTypeDesc', 'WmsDebitTypeDesc',
          # Raf fisleri (Raf Takip menusu): satir okutmak stok motoruna yazar, yalniz WmsShelfProcessesController'dan yazilir.
          'WmsShelfProcess', 'WmsShelfProcessLine'}

# Adi dil tablosunda (XxxDesc, LangCode -> WmsDataLanguage; Nebim cdXxxDesc) duran tanimlar. Kural (kullanici, 2026-12-21): tanimin adi
# ana tabloda tutulmaz. Uretilen uc adi ana kayitla birlikte okur / yazar (IWmsDescriptionService): istekte Descriptions (dil + ad,
# yeni kayitta zorunlu dil TR), yanitta ad (TR) ve Descriptions; arama adda da calisir; kayitli tanimin kodu degistirilemez (ad
# tablosu koda bagli). Deger: (ad tablosu sinifi, kod alani, ad alani). Kodu tek alan olan tanimlar icindir.
DESCRIBED = {
    'WmsColor': ('WmsColorDesc', 'ColorCode', 'ColorDescription'),
    'WmsCountry': ('WmsCountryDesc', 'CountryCode', 'CountryDescription'),
    'WmsState': ('WmsStateDesc', 'StateCode', 'StateDescription'),
    'WmsCity': ('WmsCityDesc', 'CityCode', 'CityDescription'),
    'WmsDistrict': ('WmsDistrictDesc', 'DistrictCode', 'DistrictDescription'),
    'WmsTaxOffice': ('WmsTaxOfficeDesc', 'TaxOfficeCode', 'TaxOfficeDescription'),
    'WmsCurrency': ('WmsCurrencyDesc', 'CurrencyCode', 'CurrencyDescription'),
    'WmsBatch': ('WmsBatchDesc', 'BatchCode', 'BatchDescription'),
    'WmsOffice': ('WmsOfficeDesc', 'OfficeCode', 'OfficeDescription'),
    'WmsItemBarcodeType': ('WmsItemBarcodeTypeDesc', 'BarcodeTypeCode', 'BarcodeTypeDescription'),
    'WmsCommunicationType': ('WmsCommunicationTypeDesc', 'CommunicationTypeCode', 'CommunicationTypeDescription'),
    'WmsItemType': ('WmsItemTypeDesc', 'ItemTypeCode', 'ItemTypeDescription'),
    'WmsPaymentType': ('WmsPaymentTypeDesc', 'PaymentTypeCode', 'PaymentTypeDescription'),
    'WmsCreditCardPaymentType': ('WmsCreditCardPaymentTypeDesc', 'CreditCardPaymentTypeCode', 'CreditCardPaymentTypeDescription'),
    'WmsCashTransType': ('WmsCashTransTypeDesc', 'CashTransTypeCode', 'CashTransTypeDescription'),
    'WmsBankTransType': ('WmsBankTransTypeDesc', 'BankTransTypeCode', 'BankTransTypeDescription'),
    'WmsDebitType': ('WmsDebitTypeDesc', 'DebitTypeCode', 'DebitTypeDescription'),
}

# CompanyId'si olmayan belge alt satirlari -> (ust belgeye baglandigi kolon, ust belge). Sirketi ust belgeden bulunur;
# API'de ayni eslesme WmsRecordCompanyResolver.ParentReferences'tadir, ikisi birlikte degisir.
# CompanyId'si ve baska kayda baglantisi olmayan tablolar ortak kod tablosudur: herkes okur, yalniz Sistem Yoneticisi degistirir.
CHILD_PARENT = {
    'WmsOrderPostalAddress': ('OrderHeaderId', 'WmsOrder'),
    'WmsOrderLineCurrency': ('OrderLineId', 'WmsOrderLine'),
    'WmsInvoicePostalAddress': ('InvoiceHeaderId', 'WmsInvoice'),
    'WmsInvoiceLineCurrency': ('InvoiceLineId', 'WmsInvoiceLine'),
    'WmsShipmentPostalAddress': ('ShipmentHeaderId', 'WmsShipment'),
    'WmsCreditCardPaymentLineCurrency': ('CreditCardPaymentLineId', 'WmsCreditCardPaymentLine'),
    'WmsCashTransactionLineCurrency': ('CashLineId', 'WmsCashTransactionLine'),
    'WmsBankTransactionLineCurrency': ('BankLineId', 'WmsBankTransactionLine'),
    'WmsDebitLineCurrency': ('DebitLineId', 'WmsDebitLine'),
    'WmsPaymentLineCurrency': ('PaymentLineId', 'WmsPaymentLine'),
    'WmsCurrAccBookCurrency': ('CurrAccBookId', 'WmsCurrAccBook'),
}

# Firma veritabanina tasinmayan, her zaman ana veritabaninda (BgzHub) duran tablolar: yalniz Siparis Takip & Iade
# tablolari. Repository'leri WmsHubDbContext alir; sirketten bagimsiz ortak tanimlar (il, para birimi...) firma
# veritabanindadir. API'de ayni kural WmsHubEntities'tedir, firma veritabanini kuran aracta (tools/company-db) da vardir;
# ucu birlikte degisir.
ORDER_TRACKING = re.compile(r'^Wms(ReturnClaim|OrderTracking|BeforeReturn|AfterReturn|OrderShipment)')


def is_hub(entity):
    return bool(ORDER_TRACKING.match(entity['cls']))


# Uretilen DTO / servise girmeyen kolonlar: degerini el yazimi servisler yazar. Guncelleme istegine girerlerse
# gondermeyen ekran kayittaki degeri (orn. hediye ceki kodu) bosaltir.
SERVICE_OWNED = {
    'WmsReturnClaim': {'DecidedDate', 'ApprovalRuleName', 'ExchangeOrderNumber', 'ExchangeOrderDate',
                       'GiftVoucherCode', 'GiftVoucherAmount', 'GiftVoucherDate', 'SiteActionDate'},
    'WmsReturnClaimLine': {'ItemDescription', 'VariantDescription', 'UnitPrice',
                           'ExchangeVariantId', 'ExchangeVariantDescription'},
}

# Yalniz okunan entity'ler: stok tablolarina yalniz stok motoru (IWmsStockService) yazar, uretilmis controller'da ekleme /
# guncelleme / silme ucu olmaz (bkz. API CLAUDE.md 5.8 "Stok yalniz stok motorundan degisir").
READ_ONLY = {'WmsStock', 'WmsWarehouseStock', 'WmsShelfStock', 'WmsShelfTransaction'}

WRITE_ACTIONS = re.compile(r'\n\n    /// <summary>\n    /// Yeni kay.*?(?=\n}\n$)', re.S)


def controller_text(entity, text):
    """READ_ONLY entity'nin controller'indan yazma uclarini (Create / Update / Delete) cikarir."""
    if entity['cls'] not in READ_ONLY:
        return text
    text = text.replace('\r\n', '\n')
    stripped = WRITE_ACTIONS.sub('', text)
    assert stripped != text, entity['cls']
    return stripped


# Kayit ekleme / guncelleme / silmesi ekranin menusune bagli entity'ler -> Api.Common.MenuUrls sabiti.
# Okuma uclari menu istemez: baska ekranlar da okur (orn. Iade Talepleri iade nedenlerini).
WRITE_MENU = {
    'WmsReturnClaimReason': 'OrderTrackingSettings',
    'WmsBeforeReturnClaimInstruction': 'OrderTrackingSettings',
    'WmsReturnClaimCargoCompany': 'OrderTrackingSettings',
    'WmsOrderTrackingSetting': 'OrderTrackingSettings',
}

# Hata mesajlarinda kullanilan Turkce adlar.
TR = {
    'WmsBatch': 'Parti', 'WmsBatchDesc': 'Parti açıklaması',
    'WmsCity': 'İl', 'WmsCityDesc': 'İl açıklaması',
    'WmsClaim': 'İade', 'WmsClaimLine': 'İade satırı',
    'WmsReturnClaimStatus': 'İade durumu',
    'WmsClaimStatusMapping': 'İade durumu eşlemesi',
    'WmsCodeSequence': 'Kod üreteci',
    'WmsOrderPayment': 'Sipariş ödemesi',
    'WmsOrderType': 'Sipariş türü', 'WmsOrderTypeDesc': 'Sipariş türü açıklaması',
    'WmsProcess': 'Süreç kodu', 'WmsProcessDesc': 'Süreç kodu açıklaması',
    'WmsReturnClaim': 'Site siparişi iadesi', 'WmsReturnClaimLine': 'Site siparişi iade satırı',
    'WmsBeforeReturnClaimInstruction': 'İade öncesi bilgilendirme maddesi',
    'WmsOrderTrackingSetting': 'Sipariş takip ekranı ayarı',
    'WmsOrderTrackingSettingDefinition': 'Sipariş takip ekranı ayar tanımı',
    'WmsAfterReturnClaimAction': 'İade sonrası işlem',
    'WmsReturnClaimCargoCompany': 'İade kargo şirketi',
    'WmsReturnClaimCargo': 'İade kargo gönderisi',
    'WmsReturnClaimReason': 'İade sebebi',
    'WmsPickingInvoiceLine': 'Toplama fatura okutması', 'WmsPivotingInvoiceLine': 'Pivot fatura okutması',
    'WmsOrderStatus': 'Sipariş durumu', 'WmsOrderStatusDesc': 'Sipariş durumu açıklaması',
    'WmsTaxOffice': 'Vergi dairesi', 'WmsTaxOfficeDesc': 'Vergi dairesi açıklaması',
    'WmsColor': 'Renk', 'WmsColorDesc': 'Renk açıklaması',
    'WmsCountry': 'Ülke', 'WmsCountryDesc': 'Ülke açıklaması',
    'WmsCurrency': 'Döviz', 'WmsCurrencyDesc': 'Döviz açıklaması',
    'WmsCurrAcc': 'Cari hesap', 'WmsCurrAccPostalAddress': 'Cari adresi',
    'WmsCurrAccAttribute': 'Cari öznitelik değeri', 'WmsCurrAccAttributeDesc': 'Cari öznitelik değeri açıklaması',
    'WmsCurrAccAttributeAssignment': 'Cari özniteliği', 'WmsCurrAccCommunication': 'Cari iletişim bilgisi',
    'WmsCurrAccAttributeType': 'Cari öznitelik tipi', 'WmsCurrAccAttributeTypeDesc': 'Cari öznitelik tipi açıklaması',
    'WmsCommunicationType': 'İletişim tipi',
    'WmsCurrAccDefault': 'Cari varsayılanı', 'WmsCurrAccDesc': 'Cari açıklaması',
    'WmsCurrAccType': 'Cari tipi', 'WmsCurrAccTypeDesc': 'Cari tipi açıklaması',
    'WmsDeliveryCompany': 'Kargo firması', 'WmsDeliveryCompanyDesc': 'Kargo firması açıklaması',
    'WmsDeliveryCompanyMapping': 'Kargo firması eşlemesi',
    'WmsDistrict': 'İlçe', 'WmsDistrictDesc': 'İlçe açıklaması',
    'WmsInnerHeader': 'İç sevk belgesi', 'WmsInnerLine': 'İç sevk satırı',
    'WmsInnerProcess': 'İç sevk işlem türü', 'WmsInnerProcessDesc': 'İç sevk işlem türü açıklaması',
    'WmsIntegrationInbox': 'Entegrasyon gelen kutusu kaydı',
    'WmsInvoice': 'Fatura', 'WmsInvoiceLine': 'Fatura satırı',
    'WmsInvoiceLineCurrency': 'Fatura satırı döviz tutarı', 'WmsInvoicePostalAddress': 'Fatura adresi',
    'WmsItem': 'Ürün', 'WmsItemAttribute': 'Ürün öznitelik değeri',
    'WmsItemAttributeAssignment': 'Ürün özniteliği', 'WmsItemAttributeDesc': 'Ürün öznitelik değeri açıklaması',
    'WmsItemAttributeType': 'Ürün öznitelik tipi', 'WmsItemAttributeTypeDesc': 'Ürün öznitelik tipi açıklaması',
    'WmsItemBarcode': 'Ürün barkodu', 'WmsItemBarcodeType': 'Barkod tipi',
    'WmsItemBasePrice': 'Ürün fiyatı', 'WmsBasePrice': 'Fiyat tipi',
    'WmsBasePriceDesc': 'Fiyat tipi açıklaması',
    'WmsItemDescription': 'Ürün açıklaması', 'WmsItemImage': 'Ürün görseli','WmsItemDim1': 'Beden', 'WmsItemDim1Desc': 'Beden açıklaması',
    'WmsItemNote': 'Ürün notu', 'WmsItemTestType': 'Ürün test tipi', 'WmsItemTestTypeDesc': 'Ürün test tipi açıklaması',
    'WmsItemType': 'Ürün tipi', 'WmsItemVariant': 'Ürün varyantı',
    'WmsLabel': 'Etiket', 'WmsLabelLine': 'Etiket satırı',
    'WmsOffice': 'Ofis', 'WmsOfficePostalAddress': 'Ofis adresi',
    'WmsOrder': 'Sipariş', 'WmsOrderCargo': 'Sipariş kargo bilgisi', 'WmsOrderLine': 'Sipariş satırı',
    'WmsOrderLineCurrency': 'Sipariş satırı döviz tutarı', 'WmsOrderPostalAddress': 'Sipariş adresi',
    'WmsOrderStatusMapping': 'Sipariş durumu eşlemesi',
    'WmsPaymentMethod': 'Ödeme yöntemi', 'WmsPaymentMethodDesc': 'Ödeme yöntemi açıklaması',
    'WmsPaymentMethodMapping': 'Ödeme yöntemi eşlemesi',
    'WmsPicking': 'Toplama emri', 'WmsPickingBasket': 'Toplama sepeti', 'WmsShelfTransaction': 'Raf hareketi',
    'WmsPickingLine': 'Toplama emri satırı', 'WmsPickingType': 'Toplama emri tipi',
    'WmsPivotingShelf': 'Devreden raf', 'WmsShelf': 'Raf',
    'WmsShelfCount': 'Raf sayımı', 'WmsShelfCountLine': 'Raf sayımı satırı', 'WmsShelfCountType': 'Raf sayımı tipi',
    'WmsShelfStock': 'Raf stoğu',
    'WmsShipmentMethod': 'Sevkiyat yöntemi', 'WmsShipmentMethodDesc': 'Sevkiyat yöntemi açıklaması',
    'WmsState': 'Bölge', 'WmsStateDesc': 'Bölge açıklaması',
    'WmsStore': 'Mağaza', 'WmsStorePostalAddress': 'Mağaza adresi',
    'WmsOperationModule': 'İşlem günlüğü modülü', 'WmsOperationModuleDesc': 'İşlem günlüğü modülü açıklaması',
    'WmsLogSeverity': 'Günlük seviyesi', 'WmsLogSeverityDesc': 'Günlük seviyesi açıklaması',
    'WmsOperationLog': 'İşlem günlüğü', 'WmsOrderImportSetting': 'Sipariş aktarım ayarı',
    'WmsSettingCategory': 'Ayar kategorisi', 'WmsSettingCategoryDesc': 'Ayar kategorisi açıklaması',
    'WmsSettingDefinition': 'Ayar tanımı', 'WmsSettingDefinitionOption': 'Ayar seçeneği',
    'WmsCompanySetting': 'Şirket ayarı',
    'WmsStock': 'Stok hareketi', 'WmsSyncState': 'Senkronizasyon durumu',
    'WmsWarehouse': 'Depo', 'WmsWarehousePostalAddress': 'Depo adresi', 'WmsWarehouseType': 'Depo tipi',
}

HEADER = ('// <auto-generated>\r\n'
          '// Bu dosya Migrations/Wms/generate-api.py tarafindan uretilmistir.\r\n'
          '// Elle duzenlemeyin; ozellestirmek icin entity adini MANUAL kumesine ekleyip dosyayi tasiyin.\r\n'
          '// </auto-generated>\r\n')


def kebab(name):
    return re.sub(r'(?<!^)(?=[A-Z0-9])', '-', name).lower().replace('--', '-')


def write(path, text):
    io.open(path, 'w', encoding='utf-8', newline='\r\n').write(text.replace('\r\n', '\n'))


# ── entity'leri oku ─────────────────────────────────────────────────────────
entities = []
for fname in sorted(os.listdir(ENTITY_DIR)):
    if not fname.endswith('.cs'):
        continue
    src = io.open(os.path.join(ENTITY_DIR, fname), encoding='utf-8').read()
    cls = re.search(r'public class (\w+) : WmsBaseEntity', src)
    if not cls:
        continue
    cls = cls.group(1)
    table = re.search(r'<summary>dbo\.(\w+)</summary>', src)
    if not table:
        # El yazimi entity'nin ozetinde tablo adi bulunmayabilir
        if cls in MANUAL:
            continue
        raise SystemExit('%s: ozetinde tablo adi yok (<summary>dbo.Tablo</summary>)' % cls)
    table = table.group(1)
    props = [{'type': t, 'name': n}
             for t, n in re.findall(r'public ([\w?\[\]]+) (\w+) \{ get; set; \}', src)
             if n not in SERVICE_OWNED.get(cls, ())]
    entities.append({'cls': cls, 'table': table, 'props': props,
                     'all_props': [{'type': t, 'name': n}
                                   for t, n in re.findall(r'public ([\w?\[\]]+) (\w+) \{ get; set; \}', src)],
                     'tr': TR.get(cls, cls),
                     'short': cls[3:] if cls.startswith('Wms') else cls,
                     # Rota tablo adindan turetilir: WmsOrderLines -> order-lines (tekil sinif adi degil,
                     # boylece belge tablolari cogul kalir ve el yazimi controller'larla tutarli olur).
                     'route': kebab(table[3:] if table.startswith('Wms') else table)})

# Sirketi belirsiz tablo denetimsiz uc uretmesin: dosyalar silinmeden once durulur.
for e in entities:
    if (e['cls'] not in MANUAL and e['cls'] not in CHILD_PARENT
            and not any(p['name'] == 'CompanyId' for p in e['props'])
            and any(p['type'].startswith('Guid') for p in e['props'])):
        raise SystemExit("%s: CompanyId yok ama baska kayda bagli; CHILD_PARENT'a (ve WmsRecordCompanyResolver'a) ekleyin"
                         % e['cls'])

for d in OUT.values():
    os.makedirs(d, exist_ok=True)
    for f in os.listdir(d):
        if f.endswith('.cs'):
            os.remove(os.path.join(d, f))

errors, registrations = [], []
generated = 0

for e in entities:
    cls, short, tr = e['cls'], e['short'], e['tr']
    # Turkce adi olmayan el yazimi tablolarin hatalari WmsErrors.cs'tedir.
    if cls not in MANUAL or cls in TR:
        errors.append('        /// <summary>%s bulunamadı.</summary>\r\n'
                      '        public static AppException %sNotFound => new("WMS_%s_001", "%s bulunamadı.", (int)HttpStatusCode.NotFound);'
                      % (tr, cls, short.upper(), tr))

    if cls in MANUAL:
        continue
    generated += 1

    has_company = any(p['name'] == 'CompanyId' for p in e['props'])
    # Belge alt satiri: sirketi ust belgesinden gelir (kolon, ust belgenin kisa adi).
    parent_column, parent_short = CHILD_PARENT.get(cls, (None, None))
    parent_short = parent_short[3:] if parent_short else None
    is_company_record = has_company or parent_column is not None
    # Hesaplanan ve satir surumu kolonlari yazilamaz.
    writable = [p for p in e['props'] if p['name'] not in ('FirstLastName', 'RowVersion')]
    updatable = [p for p in writable if p['name'] != 'CompanyId']

    def params(props, indent='        '):
        return ',\r\n'.join('%s%s %s' % (indent, p['type'], p['name']) for p in props)

    # ── DTO ────────────────────────────────────────────────────────────────
    described = DESCRIBED.get(cls)
    if described:
        desc_cls, desc_code, desc_text = described
        code_type = next(p['type'] for p in e['props'] if p['name'] == desc_code)
    name_props = ([{'type': 'string?', 'name': desc_text},
                   {'type': 'IReadOnlyList<WmsDescriptionItem>', 'name': 'Descriptions'}] if described else [])
    req_names = [{'type': 'IReadOnlyList<WmsDescriptionItem>?', 'name': 'Descriptions'}] if described else []
    resp_props = [{'type': 'Guid', 'name': 'Id'}] + e['props'] + name_props + [
        {'type': 'Guid', 'name': 'CreatedUserId'}, {'type': 'DateTime', 'name': 'CreatedDate'},
        {'type': 'Guid', 'name': 'LastUpdatedUserId'}, {'type': 'DateTime', 'name': 'UpdatedDate'}]
    dto_usings = 'using System;\r\nusing System.Collections.Generic;\r\nusing Wms.Application.DTOs.Common;' if described else 'using System;'
    write(os.path.join(OUT['dto'], short + 'Dtos.cs'), HEADER + dto_usings + """

namespace Wms.Application.DTOs.Generated
{
    /// <summary>%s (dbo.%s) yanıt modeli.</summary>
    public record %sResponse(
%s);

    public record Create%sRequest(
%s);

    public record Update%sRequest(
%s);
}
""" % (tr, e['table'], short, params(resp_props), short, params(writable + req_names), short, params(updatable + req_names)))

    # ── repository ─────────────────────────────────────────────────────────
    write(os.path.join(OUT['irepo'], 'I%sRepository.cs' % short), HEADER + """using Application.Repositories;
using Wms.Domain.Entities;

namespace Wms.Application.Repositories.Generated
{
    public interface I%sRepository : IRepository<%s>
    {
    }
}
""" % (short, cls))

    write(os.path.join(OUT['repo'], '%sRepository.cs' % short), HEADER + """using Wms.Application.Repositories.Generated;
using Wms.Domain.Entities;
using Wms.Persistance.Context;

namespace Wms.Persistance.Concretes.Repositories.Generated
{
    public class %sRepository : WmsRepository<%s>, I%sRepository
    {
        public %sRepository(%s context) : base(context)
        {
        }
    }
}
""" % (short, cls, short, short, 'WmsHubDbContext' if is_hub(e) else 'WmsDbContext'))

    # ── service arayuzu ────────────────────────────────────────────────────
    # Listeleme yalnizca sayfali sunulur: sirketli tabloda ve belge alt satirlarinda CompanyId istekten gelir,
    # ortak kod tablolarinda (CompanyId'siz) admin sayfalamasi kullanilir.
    request_type = 'PaginationRequest' if is_company_record else 'AdminPaginationRequest'
    list_sig = ('/// <summary>Kayıtları sayfalayarak getirir (arama + sıralama).</summary>\r\n'
                '        Task<PagedResult<%sResponse>> GetPagedAsync(%s request, CancellationToken cancellationToken = default);'
                % (short, request_type))
    write(os.path.join(OUT['isvc'], 'I%sService.cs' % short), HEADER + """using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Wms.Application.DTOs.Generated;

namespace Wms.Application.Services.Generated
{
    /// <summary>%s (dbo.%s) CRUD sözleşmesi.</summary>
    public interface I%sService
    {
        %s
        Task<%sResponse> GetByIdAsync(Guid id);
        Task<%sResponse> CreateAsync(Create%sRequest request, Guid userId);
        Task UpdateAsync(Guid id, Update%sRequest request, Guid userId);
        Task DeleteAsync(Guid id);
    }
}
""" % (tr, e['table'], short, list_sig, short, short, short, short))

    # ── service ────────────────────────────────────────────────────────────
    # Arama tablonun metin kolonlarinda, siralama da tum kolonlarinda calisir; ikisi de
    # entity'den uretilir, boylece yeni kolon eklendiginde listeleme kendiliginden kapsar.
    search_props = [p for p in e['props'] if p['type'] in ('string', 'string?')]
    if search_props or described:
        conditions = ' ||\r\n                    '.join(
            [('x.%s.ToLower().Contains(searchTerm)' % p['name']) if p['type'] == 'string'
             else ('(x.%s != null && x.%s.ToLower().Contains(searchTerm))' % (p['name'], p['name']))
             for p in search_props] +
            # Ad her dilde aranir
            (['nameRows.Any(d => %sd.%s == x.%s && d.%s.ToLower().Contains(searchTerm))'
              % ('d.CompanyId == x.CompanyId && ' if has_company else '', desc_code, desc_code, desc_text)] if described else []))
        names_query = ('\r\n                var nameRows = _descriptions.Query<%s>();' % desc_cls) if described else ''
        search_block = """
            if (!string.IsNullOrWhiteSpace(request.SearchTerm))
            {
                var searchTerm = request.SearchTerm.ToLowerInvariant();%s
                query = query.Where(x =>
                    %s);
            }
""" % (names_query, conditions)
    else:
        search_block = ''

    sort_props, seen_sorts = [], set()
    for p in e['props'] + [{'type': 'DateTime', 'name': 'CreatedDate'}, {'type': 'DateTime', 'name': 'UpdatedDate'}]:
        if p['type'] == 'byte[]' or p['name'] in seen_sorts:
            continue
        seen_sorts.add(p['name'])
        sort_props.append(p)
    sort_cases = '\r\n'.join(
        '                "%s" => request.SortDescending ? query.OrderByDescending(x => x.%s) : query.OrderBy(x => x.%s),'
        % (p['name'].lower(), p['name'], p['name']) for p in sort_props)

    if has_company:
        source_query = 'var query = _repository.GetWhere(x => x.CompanyId == request.CompanyId, tracking: false);'
    elif parent_column:
        source_query = ('// Satırın şirketi üst belgesindedir\r\n'
                        '            var parents = _parentRepository.GetWhere(p => p.CompanyId == request.CompanyId, tracking: false);\r\n'
                        '            var query = _repository.GetWhere(x => parents.Any(p => p.Id == x.%s), tracking: false);'
                        % parent_column)
    else:
        source_query = 'var query = _repository.GetAll(tracking: false);'
    list_impl = """        /// <summary>
        /// Kayıtları sayfalayarak getirir. Listeleme tüm tabloyu asla çekmez: sayfa boyutu
        /// WmsPagination sınırlarına kıstırılır, sıralama yoksa en yeni kayıt başa gelir.
        /// </summary>
        public async Task<PagedResult<%sResponse>> GetPagedAsync(%s request, CancellationToken cancellationToken = default)
        {
            var pageNumber = WmsPagination.NormalizePageNumber(request.PageNumber);
            var pageSize = WmsPagination.NormalizePageSize(request.PageSize);

            %s
%s
            var totalCount = await query.CountAsync(cancellationToken);

            query = request.SortBy?.ToLowerInvariant() switch
            {
%s
                _ => query.OrderByDescending(x => x.CreatedDate)
            };

            var entities = await query
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);
%s
            return PagedResult<%sResponse>.Create(
                entities.Select(%s).ToList(), pageNumber, pageSize, totalCount);
        }""" % (short, request_type, source_query, search_block, sort_cases,
       ('\r\n            var names = await _descriptions.GetAsync<%s, %s>(%s, entities.Select(x => x.%s), cancellationToken);\r\n'
        % (desc_cls, code_type, 'request.CompanyId' if has_company else 'null', desc_code)) if described else '',
       short, 'x => MapToResponse(x, names)' if described else 'MapToResponse')

    assigns_create = '\r\n'.join('                %s = request.%s,' % (p['name'], p['name']) for p in writable)
    assigns_update = '\r\n'.join('            entity.%s = request.%s;' % (p['name'], p['name']) for p in updatable)
    map_args_described = ',\r\n'.join(['                entity.Id'] +
                                      ['                entity.%s' % p['name'] for p in e['props']] +
                                      ['                WmsDescriptionNames.Default(descriptions)', '                descriptions',
                                       '                entity.CreatedUserId', '                entity.CreatedDate',
                                       '                entity.LastUpdatedUserId', '                entity.UpdatedDate'])
    map_args = ',\r\n'.join(['                entity.Id'] +
                            ['                entity.%s' % p['name'] for p in e['props']] +
                            ['                entity.CreatedUserId', '                entity.CreatedDate',
                             '                entity.LastUpdatedUserId', '                entity.UpdatedDate'])

    parent_field = '        private readonly I%sRepository _parentRepository;\r\n' % parent_short if parent_short else ''
    parent_param = ', I%sRepository parentRepository' % parent_short if parent_short else ''
    parent_assign = '\r\n            _parentRepository = parentRepository;' if parent_short else ''

    if described:
        company_arg = 'entity.CompanyId' if has_company else 'null'
        code_assert = ('            if (!string.Equals(entity.%s, request.%s, StringComparison.Ordinal))' % (desc_code, desc_code)
                       if code_type == 'string' else
                       '            if (entity.%s != request.%s)' % (desc_code, desc_code))
        write(os.path.join(OUT['svc'], '%sService.cs' % short), HEADER + """using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Common;
using Wms.Application.DTOs.Generated;
using Wms.Application.Repositories.Generated;
using Wms.Application.Services;
using Wms.Application.Services.Generated;
using Wms.Domain.Entities;
using Wms.Domain.Exceptions;

namespace Wms.Persistance.Concretes.Services.Generated
{
    /// <summary>%s (dbo.%s) temel CRUD işlemleri. Adı dillere göre dbo.%s'tedir, kayıtla birlikte yazılır.</summary>
    public class %sService : I%sService
    {
        private readonly I%sRepository _repository;
        private readonly IWmsDescriptionService _descriptions;
%s
        public %sService(I%sRepository repository, IWmsDescriptionService descriptions%s)
        {
            _repository = repository;
            _descriptions = descriptions;%s
        }

%s

        public async Task<%sResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw WmsErrors.%sNotFound;

            return MapToResponse(entity, await _descriptions.GetAsync<%s, %s>(%s, [entity.%s]));
        }

        /// <summary>Kaydı ve adlarını tek işlemde yazar (zorunlu dilde ad gerekir); ad tablosu koda bağlı olduğundan önce kayıt yazılır.</summary>
        public async Task<%sResponse> CreateAsync(Create%sRequest request, Guid userId)
        {
            %s? entity = null;
            await _descriptions.InTransactionAsync(async ct =>
            {
                var now = DateTime.UtcNow;
                entity = new %s
                {
                    Id = Guid.NewGuid(),
%s
                    CreatedUserId = userId,
                    LastUpdatedUserId = userId,
                    CreatedDate = now,
                    UpdatedDate = now
                };

                await _repository.AddAsync(entity);
                await _repository.SaveChangesAsync();
                await _descriptions.StageAsync<%s, %s>(%s, entity.%s, request.Descriptions ?? [], userId, ct);
            });

            return MapToResponse(entity!, await _descriptions.GetAsync<%s, %s>(%s, [entity!.%s]));
        }

        /// <summary>Kaydı günceller; Descriptions verilmişse adları ona eşitler (verilmezse adlar değişmez). Kod değiştirilemez.</summary>
        public async Task UpdateAsync(Guid id, Update%sRequest request, Guid userId)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw WmsErrors.%sNotFound;
%s
                throw WmsErrors.DefinitionCodeLocked;

%s
            entity.LastUpdatedUserId = userId;
            entity.UpdatedDate = DateTime.UtcNow;

            await _descriptions.StageAsync<%s, %s>(%s, entity.%s, request.Descriptions, userId);
            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        /// <summary>Kaydı siler; adları veritabanında kayıtla birlikte silinir (ON DELETE CASCADE).</summary>
        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw WmsErrors.%sNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static %sResponse MapToResponse(%s entity, IReadOnlyDictionary<%s, IReadOnlyList<WmsDescriptionItem>> names)
        {
            var descriptions = names.GetValueOrDefault(entity.%s) ?? [];
            return new(
%s);
        }
    }
}
""" % (tr, e['table'], desc_cls[3:], short, short, short, parent_field, short, short, parent_param, parent_assign, list_impl,
       short, cls, desc_cls, code_type, company_arg, desc_code,
       short, short, cls, cls, '\r\n'.join('                    %s = request.%s,' % (p['name'], p['name']) for p in writable),
       desc_cls, code_type, company_arg, desc_code, desc_cls, code_type, company_arg, desc_code,
       short, cls, code_assert, assigns_update, desc_cls, code_type, company_arg, desc_code, cls,
       short, cls, code_type, desc_code, map_args_described))
    else:
      write(os.path.join(OUT['svc'], '%sService.cs' % short), HEADER + """using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.DTOs.Common;
using Microsoft.EntityFrameworkCore;
using Wms.Application.DTOs.Common;
using Wms.Application.DTOs.Generated;
using Wms.Application.Repositories.Generated;
using Wms.Application.Services.Generated;
using Wms.Domain.Entities;
using Wms.Domain.Exceptions;

namespace Wms.Persistance.Concretes.Services.Generated
{
    /// <summary>%s (dbo.%s) temel CRUD işlemleri.</summary>
    public class %sService : I%sService
    {
        private readonly I%sRepository _repository;
%s
        public %sService(I%sRepository repository%s)
        {
            _repository = repository;%s
        }

%s

        public async Task<%sResponse> GetByIdAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw WmsErrors.%sNotFound;

            return MapToResponse(entity);
        }

        public async Task<%sResponse> CreateAsync(Create%sRequest request, Guid userId)
        {
            var now = DateTime.UtcNow;
            var entity = new %s
            {
                Id = Guid.NewGuid(),
%s
                CreatedUserId = userId,
                LastUpdatedUserId = userId,
                CreatedDate = now,
                UpdatedDate = now
            };

            await _repository.AddAsync(entity);
            await _repository.SaveChangesAsync();

            return MapToResponse(entity);
        }

        public async Task UpdateAsync(Guid id, Update%sRequest request, Guid userId)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw WmsErrors.%sNotFound;

%s
            entity.LastUpdatedUserId = userId;
            entity.UpdatedDate = DateTime.UtcNow;

            _repository.Update(entity);
            await _repository.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity is null)
                throw WmsErrors.%sNotFound;

            _repository.Remove(entity);
            await _repository.SaveChangesAsync();
        }

        private static %sResponse MapToResponse(%s entity) =>
            new(
%s);
    }
}
""" % (tr, e['table'], short, short, short, parent_field, short, short, parent_param, parent_assign, list_impl, short, cls, short, short, cls,
       assigns_create, short, cls, assigns_update, cls, short, cls, map_args))

    # ── controller ─────────────────────────────────────────────────────────
    # Listeleme yalnizca sayfali uctan yapilir; filtre govdede geldigi icin POST kullanilir.
    scope = ('Şirketin %s kayıtlarını' % tr.lower()) if is_company_record else ('%s kayıtlarını' % tr)
    list_action = """    /// <summary>
    /// %s sayfalayarak getirir (SearchTerm ile arama, SortBy/SortDescending ile sıralama).
    /// </summary>
    [HttpPost("paged")]
    public async Task<ActionResult<ApiResponse<PagedResult<%sResponse>>>> GetPagedAsync([FromBody] %s request, CancellationToken cancellationToken)
    {
        var data = await _service.GetPagedAsync(request, cancellationToken);
        return Ok(ApiResponse<PagedResult<%sResponse>>.Success(data, data.TotalCount));
    }""" % (scope, short, request_type, short)

    write_menu = WRITE_MENU.get(cls)
    # Sirket kaydi sinif duzeyinde denetlenir; ortak kod tablosunu herkes okur, yalniz Sistem Yoneticisi degistirir.
    class_guard = '[WmsRecordAccessRequired(typeof(%s))]\n' % cls if is_company_record else ''
    using_entities = '\nusing Wms.Domain.Entities;' if is_company_record else ''
    write_guard = '' if is_company_record else '    [SystemAdminRequired]\n'
    if write_menu:
        write_guard += '    [MenuAccessRequired(MenuUrls.%s)]\n' % write_menu

    write(os.path.join(OUT['ctrl'], '%sController.cs' % short), controller_text(e, HEADER + """using Api.Common;
using Api.Common.Models;
using Application.DTOs.Common;
using Microsoft.AspNetCore.Mvc;
using Wms.Application.DTOs.Generated;
using Wms.Application.Services.Generated;%s

namespace Api.Controllers.Wms.Generated;

/// <summary>%s (dbo.%s).</summary>
%s[Route("api/wms/%s")]
public class %sController : WmsControllerBase
{
    private readonly I%sService _service;

    public %sController(I%sService service)
    {
        _service = service;
    }

%s

    /// <summary>
    /// Id'ye göre kayıt getirir.
    /// </summary>
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ApiResponse<%sResponse>>> GetByIdAsync(Guid id)
    {
        var data = await _service.GetByIdAsync(id);
        return Ok(ApiResponse<%sResponse>.Success(data));
    }

    /// <summary>
    /// Yeni kayıt oluşturur.
    /// </summary>
    [HttpPost]
%s    public async Task<ActionResult<ApiResponse<%sResponse>>> CreateAsync([FromBody] Create%sRequest request)
    {
        var data = await _service.CreateAsync(request, RequiredUserId);
        var response = ApiResponse<%sResponse>.Created(data);
        return CreatedAtAction("GetById", new { id = data.Id }, response);
    }

    /// <summary>
    /// Mevcut kaydı günceller.
    /// </summary>
    [HttpPost("update/{id:guid}")]
%s    public async Task<ActionResult<ApiResponse<object>>> UpdateAsync(Guid id, [FromBody] Update%sRequest request)
    {
        await _service.UpdateAsync(id, request, RequiredUserId);
        return Ok(ApiResponse<object>.NoContent("%s başarıyla güncellendi."));
    }

    /// <summary>
    /// Kaydı siler.
    /// </summary>
    [HttpPost("delete/{id:guid}")]
%s    public async Task<ActionResult<ApiResponse<object>>> DeleteAsync(Guid id)
    {
        await _service.DeleteAsync(id);
        return Ok(ApiResponse<object>.NoContent("%s başarıyla silindi."));
    }
}
""" % (using_entities, tr, e['table'], class_guard, e['route'], short, short, short, short, list_action,
       short, short, write_guard, short, short, short, write_guard, short, tr, write_guard, tr)))

    registrations.append('            services.AddScoped<I%sRepository, %sRepository>();\r\n'
                         '            services.AddScoped<I%sService, %sService>();'
                         % (short, short, short, short))

# ── hata katalogu ───────────────────────────────────────────────────────────
write(os.path.join(ROOT, 'Core', 'Wms.Domain', 'Exceptions', 'WmsErrors.Generated.cs'),
      HEADER + """using System.Net;
using Domain.Exceptions;

namespace Wms.Domain.Exceptions
{
    /// <summary>Her WMS tablosu için "bulunamadı" hatası.</summary>
    public static partial class WmsErrors
    {
%s
    }
}
""" % ('\r\n\r\n'.join(errors)))

# ── DI kaydi ────────────────────────────────────────────────────────────────
write(os.path.join(ROOT, 'Infrastructure', 'Wms.Persistance', 'WmsServiceRegistration.Generated.cs'),
      HEADER + """using Microsoft.Extensions.DependencyInjection;
using Wms.Application.Repositories.Generated;
using Wms.Application.Services.Generated;
using Wms.Persistance.Concretes.Repositories.Generated;
using Wms.Persistance.Concretes.Services.Generated;

namespace Wms.Persistance
{
    public static partial class WmsServiceRegistration
    {
        /// <summary>Üretilmiş repository + service çiftlerini kaydeder.</summary>
        private static void AddWmsGeneratedServices(IServiceCollection services)
        {
%s
        }
    }
}
""" % ('\r\n'.join(registrations)))

print('%d entity islendi, %d tanesi icin CRUD uretildi (MANUAL: %s)'
      % (len(entities), generated, ', '.join(sorted(MANUAL))))
missing = [e['cls'] for e in entities if e['cls'] not in TR]
if missing:
    print('Turkce adi olmayanlar (sinif adi kullanildi): %s' % ', '.join(missing))
