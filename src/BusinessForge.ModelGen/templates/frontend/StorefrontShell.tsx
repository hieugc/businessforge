import React, { useMemo, useState } from 'react';
import { ApiError, createApiClient } from './generated/api-client';
import { creates } from './generated/creates';
import { uiDesign } from './generated/uiDesign';

type Row = Record<string, unknown>;
type QueryInfo = { featureId: string; name: string; entity: string; path: string; fields: readonly string[] };
type WidgetInfo = { id: string; title: string; metricType?: string; kind?: string; entityId?: string; resourceId?: string };
type PageInfo = { id: string; title: string; route?: string };

export interface StorefrontShellProps {
  token: string;
  queries: readonly QueryInfo[];
  activeQuery?: QueryInfo;
  rows: readonly Row[];
  loading: boolean;
  error: string;
  canCreate: boolean;
  onSelectQuery: (featureId: string) => void;
  onSwitchToAdmin: () => void;
  onOpenCreate: () => void;
  onRefresh: () => void;
  onSignOut: () => void;
}

function pickField(row: Row, candidates: readonly string[]): unknown {
  const keys = Object.keys(row);
  for (const cand of candidates) {
    const found = keys.find((k) => k.toLowerCase() === cand.toLowerCase());
    if (found !== undefined && row[found] !== null && row[found] !== undefined && String(row[found]).trim() !== '') {
      return row[found];
    }
  }
  return undefined;
}

function formatMoney(value: unknown): string {
  const num = typeof value === 'number' ? value : Number(value);
  if (!Number.isFinite(num)) return String(value ?? '');
  return new Intl.NumberFormat('vi-VN', { style: 'currency', currency: 'VND', maximumFractionDigits: 0 }).format(num);
}

const FALLBACK_IMAGE =
  'data:image/svg+xml;utf8,' +
  encodeURIComponent(
    '<svg xmlns="http://www.w3.org/2000/svg" width="320" height="220" viewBox="0 0 320 220"><rect width="320" height="220" rx="16" fill="#f8fafc"/><rect x="108" y="42" width="104" height="136" rx="14" fill="#e2e8f0" stroke="#94a3b8" stroke-width="3"/><circle cx="160" cy="162" r="6" fill="#64748b"/></svg>'
  );

/**
 * Generic data-driven retail storefront shell activated when uiDesign.layouts[0].shell === "storefront".
 * Renders navigation, categories, hero highlights, product cards, detail modal, and cart/checkout from Business IR + live API rows.
 */
export function StorefrontShell({
  token,
  queries,
  activeQuery,
  rows,
  loading,
  error,
  canCreate,
  onSelectQuery,
  onSwitchToAdmin,
  onOpenCreate,
  onRefresh,
  onSignOut,
}: StorefrontShellProps) {
  const [search, setSearch] = useState('');
  const [selectedCategory, setSelectedCategory] = useState('all');
  const [selectedBrand, setSelectedBrand] = useState('all');
  const [detailRow, setDetailRow] = useState<Row | null>(null);
  const [cart, setCart] = useState<Array<{ key: string; title: string; price: number; qty: number }>>([]);
  const [cartOpen, setCartOpen] = useState(false);
  const [customerName, setCustomerName] = useState('');
  const [customerPhone, setCustomerPhone] = useState('');
  const [checkoutStatus, setCheckoutStatus] = useState('');
  const [checkoutBusy, setCheckoutBusy] = useState(false);

  const theme = (uiDesign as unknown as { theme?: { primaryColor?: string; brandName?: string; tagline?: string; searchPlaceholder?: string } }).theme ?? {};
  const primary = theme.primaryColor || '#d70018';
  const brandName = theme.brandName || activeQuery?.entity || 'BusinessForge Store';
  const tagline = theme.tagline || 'Chính hãng · Giao nhanh · Bảo hành toàn quốc';
  const searchPlaceholder = theme.searchPlaceholder || 'Bạn cần tìm gì hôm nay?';
  const widgets = ((uiDesign as unknown as { dashboardWidgets?: readonly WidgetInfo[] }).dashboardWidgets ?? []) as readonly WidgetInfo[];
  const pages = ((uiDesign as unknown as { pages?: readonly PageInfo[] }).pages ?? []) as readonly PageInfo[];

  const categories = useMemo(() => {
    const set = new Set<string>();
    for (const r of rows) {
      const cat = pickField(r, ['categoryName', 'category', 'groupName', 'type']);
      if (cat !== undefined) set.add(String(cat));
    }
    return Array.from(set);
  }, [rows]);

  const brands = useMemo(() => {
    const set = new Set<string>();
    for (const r of rows) {
      const b = pickField(r, ['brand', 'manufacturer', 'vendor']);
      if (b !== undefined) set.add(String(b));
    }
    return Array.from(set);
  }, [rows]);

  const filteredRows = useMemo(() => {
    const q = search.trim().toLowerCase();
    return rows.filter((row) => {
      if (selectedCategory !== 'all') {
        const cat = pickField(row, ['categoryName', 'category', 'groupName', 'type']);
        if (String(cat ?? '') !== selectedCategory) return false;
      }
      if (selectedBrand !== 'all') {
        const b = pickField(row, ['brand', 'manufacturer', 'vendor']);
        if (String(b ?? '') !== selectedBrand) return false;
      }
      if (!q) return true;
      return Object.values(row).some((v) => v !== null && v !== undefined && String(v).toLowerCase().includes(q));
    });
  }, [rows, search, selectedCategory, selectedBrand]);

  const orderCreateOp = useMemo(
    () =>
      creates.find((c) => /order|cart|checkout/i.test(c.entity) || /order|cart/i.test(c.path)) ??
      null,
    [],
  );

  function addToCart(row: Row) {
    const id = String(pickField(row, ['id', 'sku', 'code']) ?? Math.random());
    const title = String(pickField(row, ['name', 'title', 'label']) ?? 'Item');
    const rawPrice = Number(pickField(row, ['price', 'salePrice', 'amount', 'unitPrice']) ?? 0);
    const price = Number.isFinite(rawPrice) ? rawPrice : 0;
    setCart((prev) => {
      const idx = prev.findIndex((i) => i.key === id);
      if (idx >= 0) return prev.map((item, i) => (i === idx ? { ...item, qty: item.qty + 1 } : item));
      return [...prev, { key: id, title, price, qty: 1 }];
    });
    setCartOpen(true);
  }

  async function submitCheckout(e: React.FormEvent) {
    e.preventDefault();
    if (!orderCreateOp || !cart.length || checkoutBusy) return;
    setCheckoutStatus('');
    setCheckoutBusy(true);
    try {
      const totalAmount = cart.reduce((sum, item) => sum + item.price * item.qty, 0);
      const totalQty = cart.reduce((sum, item) => sum + item.qty, 0);
      const summary = cart.map((i) => `${i.title} x${i.qty}`).join(', ');
      const payload: Record<string, unknown> = {};
      for (const f of orderCreateOp.fields) {
        const k = f.wireName.toLowerCase();
        if (k.includes('customer') || k.includes('buyer') || k === 'name') payload[f.wireName] = customerName.trim() || 'Khách hàng';
        else if (k.includes('phone') || k.includes('mobile')) payload[f.wireName] = customerPhone.trim() || '0900000000';
        else if (k.includes('product') || k.includes('item') || k.includes('summary')) payload[f.wireName] = summary;
        else if (k.includes('qty') || k.includes('quantity')) payload[f.wireName] = f.inputKind === 'number' ? totalQty : String(totalQty);
        else if (k.includes('total') || k.includes('amount') || k.includes('price')) payload[f.wireName] = f.inputKind === 'number' ? totalAmount : String(totalAmount);
        else if (k.includes('status')) payload[f.wireName] = 'Pending';
        else payload[f.wireName] = f.inputKind === 'number' ? 0 : '-';
      }
      await createApiClient('', () => token).request(orderCreateOp.path, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(payload),
      });
      setCart([]);
      setCheckoutStatus('Đặt hàng thành công và đã lưu vào hệ thống.');
      onRefresh();
    } catch (err) {
      if (err instanceof ApiError && err.status === 403) {
        setCheckoutStatus('Tài khoản hiện tại chỉ có quyền xem (403). Đăng nhập Editor để đặt hàng.');
      } else {
        setCheckoutStatus(err instanceof Error ? err.message : 'Không thể tạo đơn hàng.');
      }
    } finally {
      setCheckoutBusy(false);
    }
  }

  const cartCount = cart.reduce((s, i) => s + i.qty, 0);
  const cartTotal = cart.reduce((s, i) => s + i.price * i.qty, 0);

  return (
    <div style={{ minHeight: '100vh', background: '#f4f6f8', color: '#111827', fontFamily: 'Inter, system-ui, sans-serif' }}>
      <div style={{ background: '#111827', color: '#f9fafb', fontSize: 12, padding: '6px 16px', display: 'flex', justifyContent: 'space-between', flexWrap: 'wrap', gap: 8 }}>
        <span>{tagline}</span>
        <span>{pages.map((p) => p.title).join(' · ') || 'Cửa hàng trực tuyến'}</span>
      </div>

      <header style={{ position: 'sticky', top: 0, zIndex: 20, background: primary, color: '#fff', boxShadow: '0 4px 14px rgba(0,0,0,0.12)' }}>
        <div style={{ maxWidth: 1280, margin: '0 auto', padding: '12px 16px', display: 'flex', alignItems: 'center', gap: 14, flexWrap: 'wrap' }}>
          <strong style={{ fontSize: 20, letterSpacing: '-0.03em' }}>{brandName}</strong>
          <input
            type="search"
            aria-label="Tìm kiếm sản phẩm"
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            placeholder={searchPlaceholder}
            style={{ flex: '1 1 260px', minWidth: 180, padding: '9px 14px', borderRadius: 10, border: 'none', color: '#111827', background: '#fff' }}
          />
          <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
            <button type="button" onClick={() => setCartOpen((v) => !v)} style={{ padding: '8px 12px', borderRadius: 10, border: '1px solid rgba(255,255,255,0.45)', background: 'rgba(255,255,255,0.16)', color: '#fff', fontWeight: 600, cursor: 'pointer' }}>
              Giỏ hàng ({cartCount})
            </button>
            <button type="button" onClick={onSwitchToAdmin} style={{ padding: '8px 12px', borderRadius: 10, border: '1px solid rgba(255,255,255,0.45)', background: '#fff', color: primary, fontWeight: 700, cursor: 'pointer' }}>
              Quản trị dữ liệu
            </button>
            {canCreate && (
              <button type="button" onClick={onOpenCreate} style={{ padding: '8px 12px', borderRadius: 10, border: 'none', background: '#111827', color: '#fff', fontWeight: 600, cursor: 'pointer' }}>
                + Thêm mới
              </button>
            )}
            <button type="button" onClick={onSignOut} style={{ padding: '8px 10px', borderRadius: 10, border: '1px solid rgba(255,255,255,0.35)', background: 'transparent', color: '#fff', cursor: 'pointer' }}>
              Đăng xuất
            </button>
          </div>
        </div>
      </header>

      <main style={{ maxWidth: 1280, margin: '0 auto', padding: '16px', display: 'grid', gap: 18 }}>
        {queries.length > 1 && (
          <nav aria-label="Danh mục tài nguyên" style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
            {queries.map((q) => (
              <button
                key={q.featureId}
                type="button"
                onClick={() => onSelectQuery(q.featureId)}
                style={{
                  padding: '7px 14px',
                  borderRadius: 999,
                  border: `1px solid ${activeQuery?.featureId === q.featureId ? primary : '#d1d5db'}`,
                  background: activeQuery?.featureId === q.featureId ? primary : '#fff',
                  color: activeQuery?.featureId === q.featureId ? '#fff' : '#1f2937',
                  fontWeight: 600,
                  cursor: 'pointer',
                }}
              >
                {q.entity}
              </button>
            ))}
          </nav>
        )}

        <section style={{ display: 'grid', gridTemplateColumns: categories.length > 0 ? 'minmax(200px, 240px) minmax(0, 1fr)' : '1fr', gap: 16 }}>
          {categories.length > 0 && (
            <aside aria-label="Danh mục" style={{ background: '#fff', borderRadius: 14, padding: 12, border: '1px solid #e5e7eb', display: 'grid', gap: 6, alignContent: 'start' }}>
              <strong style={{ fontSize: 13, color: '#4b5563', padding: '4px 8px' }}>DANH MỤC</strong>
              <button type="button" onClick={() => setSelectedCategory('all')} style={{ textAlign: 'left', padding: '8px 10px', borderRadius: 8, border: 'none', background: selectedCategory === 'all' ? '#fee2e2' : 'transparent', color: selectedCategory === 'all' ? primary : '#111827', fontWeight: 600, cursor: 'pointer' }}>
                Tất cả ({rows.length})
              </button>
              {categories.map((cat) => (
                <button key={cat} type="button" onClick={() => setSelectedCategory(cat)} style={{ textAlign: 'left', padding: '8px 10px', borderRadius: 8, border: 'none', background: selectedCategory === cat ? '#fee2e2' : 'transparent', color: selectedCategory === cat ? primary : '#111827', fontWeight: 500, cursor: 'pointer' }}>
                  {cat}
                </button>
              ))}
            </aside>
          )}

          <div style={{ borderRadius: 16, padding: '24px 28px', background: `linear-gradient(125deg, ${primary} 0%, #1e293b 100%)`, color: '#fff', display: 'grid', gap: 14 }}>
            <div style={{ fontSize: 12, textTransform: 'uppercase', letterSpacing: '0.12em', opacity: 0.85 }}>{brandName} · Storefront</div>
            <h1 style={{ margin: 0, fontSize: 28, lineHeight: 1.2 }}>{activeQuery?.name || brandName}</h1>
            <p style={{ margin: 0, maxWidth: 640, opacity: 0.9 }}>{tagline}</p>
            {widgets.length > 0 && (
              <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(160px, 1fr))', gap: 10 }}>
                {widgets.map((w) => (
                  <div key={w.id} style={{ background: 'rgba(255,255,255,0.14)', borderRadius: 10, padding: '10px 12px' }}>
                    <div style={{ fontSize: 11, opacity: 0.8 }}>{w.metricType || w.kind || 'Highlight'}</div>
                    <strong style={{ fontSize: 14 }}>{w.title}</strong>
                  </div>
                ))}
              </div>
            )}
          </div>
        </section>

        {brands.length > 0 && (
          <div style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
            <span style={{ fontSize: 13, fontWeight: 600, color: '#4b5563' }}>Thương hiệu:</span>
            <button type="button" onClick={() => setSelectedBrand('all')} style={{ padding: '5px 12px', borderRadius: 999, border: '1px solid #d1d5db', background: selectedBrand === 'all' ? '#111827' : '#fff', color: selectedBrand === 'all' ? '#fff' : '#111827', cursor: 'pointer' }}>Tất cả</button>
            {brands.map((b) => (
              <button key={b} type="button" onClick={() => setSelectedBrand(b)} style={{ padding: '5px 12px', borderRadius: 999, border: '1px solid #d1d5db', background: selectedBrand === b ? '#111827' : '#fff', color: selectedBrand === b ? '#fff' : '#111827', cursor: 'pointer' }}>{b}</button>
            ))}
          </div>
        )}

        {error && <p role="alert" style={{ background: '#fee2e2', color: '#991b1b', padding: 12, borderRadius: 10 }}>{error}</p>}
        {loading && <p role="status">Đang tải dữ liệu từ PostgreSQL…</p>}

        <section aria-label="Danh sách sản phẩm" style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(230px, 1fr))', gap: 14 }}>
          {filteredRows.map((row, idx) => {
            const title = String(pickField(row, ['name', 'title', 'label']) ?? `${activeQuery?.entity ?? 'Item'} #${idx + 1}`);
            const brand = pickField(row, ['brand', 'categoryName', 'category']);
            const price = pickField(row, ['price', 'salePrice', 'amount', 'unitPrice']);
            const originalPrice = pickField(row, ['originalPrice', 'listPrice']);
            const specs = pickField(row, ['specs', 'description', 'summary']);
            const img = pickField(row, ['imageUrl', 'thumbnailUrl', 'photoUrl']);
            const stock = pickField(row, ['stock', 'quantity', 'status']);
            const numPrice = Number(price);
            const numOrig = Number(originalPrice);
            const discount = Number.isFinite(numPrice) && Number.isFinite(numOrig) && numOrig > numPrice
              ? Math.round(((numOrig - numPrice) / numOrig) * 100)
              : 0;

            return (
              <article key={String(row.id ?? idx)} style={{ background: '#fff', borderRadius: 14, border: '1px solid #e5e7eb', padding: 14, display: 'flex', flexDirection: 'column', gap: 10, boxShadow: '0 2px 8px rgba(15,23,42,0.04)' }}>
                <div style={{ position: 'relative', borderRadius: 10, overflow: 'hidden', background: '#f8fafc', aspectRatio: '4 / 3', display: 'grid', placeItems: 'center' }}>
                  <img
                    src={img ? String(img) : FALLBACK_IMAGE}
                    alt={title}
                    onError={(e) => { (e.currentTarget as HTMLImageElement).src = FALLBACK_IMAGE; }}
                    style={{ width: '100%', height: '100%', objectFit: 'contain' }}
                  />
                  {discount > 0 && (
                    <span style={{ position: 'absolute', top: 8, left: 8, background: primary, color: '#fff', fontSize: 11, fontWeight: 700, padding: '3px 8px', borderRadius: 999 }}>
                      -{discount}%
                    </span>
                  )}
                </div>
                {brand !== undefined && <span style={{ fontSize: 11, fontWeight: 700, color: '#4b5563', textTransform: 'uppercase' }}>{String(brand)}</span>}
                <h2 style={{ margin: 0, fontSize: 15, lineHeight: 1.35 }}>{title}</h2>
                {specs !== undefined && <p style={{ margin: 0, fontSize: 12, color: '#6b7280', lineHeight: 1.4 }}>{String(specs)}</p>}
                <div style={{ marginTop: 'auto', display: 'grid', gap: 4 }}>
                  {price !== undefined && <strong style={{ fontSize: 17, color: primary }}>{formatMoney(price)}</strong>}
                  {discount > 0 && <del style={{ fontSize: 12, color: '#9ca3af' }}>{formatMoney(originalPrice)}</del>}
                  {stock !== undefined && <small style={{ color: '#059669', fontSize: 11 }}>Kho: {String(stock)}</small>}
                </div>
                <div style={{ display: 'flex', gap: 8 }}>
                  <button type="button" onClick={() => setDetailRow(row)} style={{ flex: 1, padding: '8px 10px', borderRadius: 8, border: '1px solid #d1d5db', background: '#fff', fontWeight: 600, cursor: 'pointer' }}>
                    Chi tiết
                  </button>
                  <button type="button" onClick={() => addToCart(row)} style={{ flex: 1, padding: '8px 10px', borderRadius: 8, border: 'none', background: primary, color: '#fff', fontWeight: 700, cursor: 'pointer' }}>
                    Thêm giỏ
                  </button>
                </div>
              </article>
            );
          })}
        </section>

        {!loading && filteredRows.length === 0 && (
          <div style={{ background: '#fff', borderRadius: 14, padding: 28, textAlign: 'center', border: '1px dashed #cbd5e1' }}>
            <p style={{ margin: 0, color: '#4b5563' }}>Chưa có bản ghi phù hợp. {canCreate ? 'Nhấn "+ Thêm mới" để tạo dữ liệu thật.' : ''}</p>
          </div>
        )}
      </main>

      {detailRow && (
        <dialog open aria-label="Chi tiết sản phẩm" style={{ position: 'fixed', inset: 0, margin: 'auto', maxWidth: 520, width: '92vw', borderRadius: 16, border: '1px solid #e5e7eb', padding: 20, boxShadow: '0 24px 48px rgba(0,0,0,0.2)' }}>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 12 }}>
            <h2 style={{ margin: 0, fontSize: 18 }}>{String(pickField(detailRow, ['name', 'title']) ?? 'Chi tiết')}</h2>
            <button type="button" onClick={() => setDetailRow(null)} style={{ padding: '4px 10px', borderRadius: 8, border: '1px solid #d1d5db', background: '#fff', cursor: 'pointer' }}>Đóng</button>
          </div>
          <dl style={{ display: 'grid', gridTemplateColumns: 'auto 1fr', gap: '8px 16px', margin: 0, fontSize: 13 }}>
            {Object.entries(detailRow).map(([k, v]) => (
              <React.Fragment key={k}>
                <dt style={{ fontWeight: 700, color: '#4b5563' }}>{k}</dt>
                <dd style={{ margin: 0, overflowWrap: 'anywhere' }}>{v === null || v === undefined ? '—' : String(v)}</dd>
              </React.Fragment>
            ))}
          </dl>
        </dialog>
      )}

      {cartOpen && (
        <aside aria-label="Giỏ hàng" style={{ position: 'fixed', top: 0, right: 0, bottom: 0, width: 'min(380px, 95vw)', background: '#fff', borderLeft: '1px solid #e5e7eb', padding: 20, zIndex: 40, display: 'flex', flexDirection: 'column', gap: 12, boxShadow: '-8px 0 28px rgba(0,0,0,0.12)' }}>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
            <h2 style={{ margin: 0, fontSize: 18 }}>Giỏ hàng ({cartCount})</h2>
            <button type="button" onClick={() => setCartOpen(false)} style={{ padding: '4px 10px', borderRadius: 8, border: '1px solid #d1d5db', background: '#fff', cursor: 'pointer' }}>Đóng</button>
          </div>
          <div style={{ flex: 1, overflowY: 'auto', display: 'grid', gap: 10, alignContent: 'start' }}>
            {cart.length === 0 ? <p style={{ color: '#6b7280' }}>Giỏ hàng trống.</p> : cart.map((item) => (
              <div key={item.key} style={{ border: '1px solid #e5e7eb', borderRadius: 10, padding: 10, display: 'flex', justifyContent: 'space-between', gap: 8 }}>
                <div>
                  <strong style={{ fontSize: 13 }}>{item.title}</strong>
                  <div style={{ fontSize: 12, color: primary }}>{formatMoney(item.price)} × {item.qty}</div>
                </div>
                <button type="button" onClick={() => setCart((p) => p.filter((x) => x.key !== item.key))} style={{ alignSelf: 'center', border: 'none', background: 'transparent', color: '#dc2626', cursor: 'pointer' }}>Xóa</button>
              </div>
            ))}
          </div>
          <div style={{ borderTop: '1px solid #e5e7eb', paddingTop: 12 }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: 10 }}>
              <span>Tổng cộng</span>
              <strong style={{ color: primary }}>{formatMoney(cartTotal)}</strong>
            </div>
            {orderCreateOp && (
              <form onSubmit={submitCheckout} style={{ display: 'grid', gap: 8 }}>
                <input required placeholder="Họ tên người nhận" value={customerName} onChange={(e) => setCustomerName(e.target.value)} style={{ padding: '8px 10px', borderRadius: 8, border: '1px solid #d1d5db' }} />
                <input required placeholder="Số điện thoại" value={customerPhone} onChange={(e) => setCustomerPhone(e.target.value)} style={{ padding: '8px 10px', borderRadius: 8, border: '1px solid #d1d5db' }} />
                <button type="submit" disabled={checkoutBusy || cart.length === 0} style={{ padding: '10px 14px', borderRadius: 10, border: 'none', background: primary, color: '#fff', fontWeight: 700, cursor: 'pointer' }}>
                  {checkoutBusy ? 'Đang gửi đơn…' : 'Đặt hàng ngay'}
                </button>
              </form>
            )}
            {checkoutStatus && <p role="status" style={{ marginTop: 8, fontSize: 12, color: '#065f46' }}>{checkoutStatus}</p>}
          </div>
        </aside>
      )}
    </div>
  );
}
