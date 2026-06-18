import { useState } from 'react';
import { shoppingApi, pantryApi } from '../../services/api';
import { ShoppingItem, PantryItem } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';

interface GroupedPurchases {
  [dateStr: string]: ShoppingItem[];
}

interface PurchaseHistoryProps {
  groupedPurchases: GroupedPurchases;
  profileId: string | null;
  selectedListName: string;
  onDeleteItem: (id: string) => void;
  onReload: () => void;
}

export function PurchaseHistory({ groupedPurchases, profileId, selectedListName, onDeleteItem, onReload }: PurchaseHistoryProps) {
  const { showSnackbar } = useSnackbar();
  const alert = (msg: string) => showMessage(showSnackbar, msg);

  // NFC-e scanner state
  const [isNfceModalOpen, setIsNfceModalOpen] = useState(false);
  const [nfceItems, setNfceItems] = useState<any[]>([]);
  const [nfceTotal, setNfceTotal] = useState(0);
  const [isNfceLoading, setIsNfceLoading] = useState(false);
  const [selectedNfceItems, setSelectedNfceItems] = useState<Record<number, boolean>>({});
  const [purchaseDate, setPurchaseDate] = useState(() => new Date().toISOString().split('T')[0]);
  const [ocrLoading, setOcrLoading] = useState(false);

  // History edit state
  const [editingHistoryItemId, setEditingHistoryItemId] = useState<string | null>(null);
  const [editHistoryName, setEditHistoryName] = useState('');
  const [editHistoryQuantity, setEditHistoryQuantity] = useState('');
  const [editHistoryUnit, setEditHistoryUnit] = useState('');
  const [editHistoryPrice, setEditHistoryPrice] = useState('');

  function closeNfceModal() {
    setIsNfceModalOpen(false);
    setNfceItems([]);
    setNfceTotal(0);
    setPurchaseDate(new Date().toISOString().split('T')[0]);
  }

  const matchPantryItem = (parsedName: string, pantryList: PantryItem[]) => {
    if (!parsedName || !pantryList) return null;
    const cleanParsed = parsedName.toLowerCase().trim();

    let match = pantryList.find(p => p.name.toLowerCase().trim() === cleanParsed);
    if (match) return match;

    match = pantryList.find(p => {
      if (!p.matchPatterns) return false;
      return p.matchPatterns.some(pat => {
        const cleanPat = pat.toLowerCase().trim();
        if (!cleanPat) return false;
        return cleanParsed.includes(cleanPat) || cleanPat.includes(cleanParsed);
      });
    });
    if (match) return match;

    match = pantryList.find(p => {
      const cleanPantryName = p.name.toLowerCase().trim();
      return cleanParsed.includes(cleanPantryName) || cleanPantryName.includes(cleanParsed);
    });

    return match;
  };

  async function handleOcrUpload(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (!file) return;

    setOcrLoading(true);
    try {
      const result = await shoppingApi.parseReceiptOcr(file);
      if (result.success && result.items?.length > 0) {
        let itemsList = result.items || [];
        try {
          const pantryItems = await pantryApi.getAll();
          itemsList = itemsList.map((it: any) => {
            const matched = matchPantryItem(it.name, pantryItems);
            if (matched) {
              return { ...it, originalName: it.name, name: matched.name, unit: matched.unit || it.unit, mappedFrom: matched.name };
            }
            return it;
          });
        } catch (e) {
          console.error('Erro ao cruzar com a dispensa:', e);
        }

        setNfceItems(itemsList);
        setNfceTotal(result.total || 0);

        const checks: Record<number, boolean> = {};
        itemsList.forEach((_: any, idx: number) => { checks[idx] = true; });
        setSelectedNfceItems(checks);
      } else {
        alert('Não foi possível extrair itens deste cupom.');
      }
    } catch (err: any) {
      alert('Erro ao processar cupom fiscal por OCR: ' + err.message);
    }
    setOcrLoading(false);
  }

  async function handleConfirmNfceImport() {
    const itemsToImport = nfceItems.filter((_, idx) => selectedNfceItems[idx]);
    if (itemsToImport.length === 0) {
      alert('Selecione pelo menos um item para importar.');
      return;
    }

    setIsNfceLoading(true);
    try {
      const currentPantry = await pantryApi.getAll();
      const importDateTime = new Date(purchaseDate + 'T12:00:00Z').toISOString();

      for (const item of itemsToImport) {
        const parsedQty = parseFloat(String(item.quantity).replace(',', '.')) || 0;
        const parsedPrice = item.price ? parseFloat(String(item.price).replace(',', '.')) : 0;

        const existing = currentPantry.find(p => p.name.toLowerCase().trim() === item.name.toLowerCase().trim());
        if (existing && existing.id) {
          await pantryApi.update(existing.id, {
            ...existing,
            quantity: existing.quantity + parsedQty,
            price: parsedPrice || existing.price,
            updatedAt: new Date().toISOString()
          });
        } else {
          const newItem: PantryItem = {
            name: item.name,
            quantity: parsedQty,
            unit: item.unit,
            price: parsedPrice || null,
            profileId: profileId || undefined,
            expirationDate: null
          };
          await pantryApi.create(newItem);
        }

        const shoppingPayload: ShoppingItem = {
          name: item.name.toLowerCase(),
          quantity: parsedQty,
          unit: item.unit,
          price: parsedPrice || null,
          isChecked: true,
          checkedAt: importDateTime,
          tags: item.tags?.length > 0 ? item.tags : ['geral'],
          profileId: profileId || undefined,
          listName: selectedListName
        };
        await shoppingApi.create(shoppingPayload);
      }

      alert('Itens adicionados à dispensa com sucesso e despesas salvas!');
      closeNfceModal();
      onReload();
    } catch (err: any) {
      alert('Erro ao importar itens da nota: ' + err.message);
    }
    setIsNfceLoading(false);
  }

  async function handleSaveHistoryEdit(item: ShoppingItem) {
    if (!editHistoryName.trim() || !item.id) return;
    const qty = parseFloat(String(editHistoryQuantity).replace(',', '.')) || 1;
    const priceVal = editHistoryPrice ? parseFloat(String(editHistoryPrice).replace(',', '.')) : null;

    try {
      await shoppingApi.update(item.id, {
        ...item,
        name: editHistoryName.trim().toLowerCase(),
        quantity: qty,
        unit: editHistoryUnit,
        price: priceVal
      });
      setEditingHistoryItemId(null);
      onReload();
    } catch (err: any) {
      alert('Erro ao editar item: ' + err.message);
    }
  }

  return (
    <div>
      <div className="flex justify-between items-center" style={{ marginBottom: 'var(--space-md)' }}>
        <h3 style={{ margin: 0 }}>Histórico de Compras</h3>
        <button className="btn btn-primary" onClick={() => { setIsNfceModalOpen(true); setNfceItems([]); setNfceTotal(0); }}>
          📸 Registrar Compra (Foto/Nota)
        </button>
      </div>

      {Object.keys(groupedPurchases).length > 0 ? (
        <div className="flex flex-col gap-md">
          {Object.entries(groupedPurchases).map(([dateStr, itemsList]) => {
            const dayTotal = itemsList.reduce((sum, item) => sum + ((item.price || 0) * (item.quantity || 1)), 0);
            return (
              <div key={dateStr} className="glass-card" style={{ padding: 'var(--space-md)' }}>
                <div className="flex justify-between items-center" style={{ borderBottom: '1px solid rgba(255, 255, 255, 0.05)', paddingBottom: 8, marginBottom: 8 }}>
                  <span style={{ fontWeight: 'bold', fontSize: '1.05rem' }}>📅 {dateStr}</span>
                  <span style={{ color: 'var(--accent-success)', fontWeight: 'bold', fontSize: '1.05rem' }}>Total: R$ {dayTotal.toFixed(2).replace('.', ',')}</span>
                </div>

                <div className="flex flex-col gap-sm">
                  {itemsList.map(item => (
                    <div key={item.id} className="flex justify-between items-center" style={{ padding: '6px 0', borderBottom: '1px solid rgba(255,255,255,0.02)' }}>
                      {editingHistoryItemId === item.id ? (
                        <div className="flex flex-col gap-xs" style={{ width: '100%', background: 'var(--bg-secondary)', padding: '8px', borderRadius: 'var(--border-radius-sm)' }}>
                          <div className="grid grid-2" style={{ gap: '6px' }}>
                            <input type="text" value={editHistoryName} onChange={e => setEditHistoryName(e.target.value)} placeholder="Nome" style={{ padding: '6px', fontSize: '0.85rem' }} />
                            <input type="text" value={editHistoryPrice} onChange={e => setEditHistoryPrice(e.target.value)} placeholder="Preço R$" style={{ padding: '6px', fontSize: '0.85rem' }} />
                          </div>
                          <div className="grid grid-2" style={{ gap: '6px' }}>
                            <input type="text" value={editHistoryQuantity} onChange={e => setEditHistoryQuantity(e.target.value)} placeholder="Qtd" style={{ padding: '6px', fontSize: '0.85rem' }} />
                            <input type="text" value={editHistoryUnit} onChange={e => setEditHistoryUnit(e.target.value)} placeholder="Unidade" style={{ padding: '6px', fontSize: '0.85rem' }} />
                          </div>
                          <div className="flex gap-xs" style={{ marginTop: 6 }}>
                            <button className="btn btn-primary" style={{ padding: '4px 8px', fontSize: '0.8rem' }} onClick={() => handleSaveHistoryEdit(item)}>Salvar</button>
                            <button className="btn btn-secondary" style={{ padding: '4px 8px', fontSize: '0.8rem' }} onClick={() => setEditingHistoryItemId(null)}>Cancelar</button>
                          </div>
                        </div>
                      ) : (
                        <>
                          <div>
                            <span style={{ textTransform: 'capitalize', fontWeight: '500' }}>{item.name}</span>
                            <span style={{ color: 'var(--text-secondary)', marginLeft: 6 }}>({item.quantity} {item.unit})</span>
                          </div>
                          <div className="flex items-center gap-sm">
                            <span style={{ color: 'var(--accent-success)', fontWeight: 'bold' }}>
                              R$ {((item.price || 0) * (item.quantity || 1)).toFixed(2).replace('.', ',')}
                              <span style={{ fontSize: '0.75rem', color: 'var(--text-secondary)', fontWeight: 'normal', marginLeft: 4 }}>
                                (R$ {(item.price || 0).toFixed(2).replace('.', ',')}/un)
                              </span>
                            </span>
                            <button
                              className="btn btn-secondary"
                              style={{ padding: '4px 8px', fontSize: '0.75rem' }}
                              onClick={() => {
                                setEditingHistoryItemId(item.id!);
                                setEditHistoryName(item.name);
                                setEditHistoryQuantity(String(item.quantity));
                                setEditHistoryUnit(item.unit);
                                setEditHistoryPrice(String(item.price || ''));
                              }}
                            >
                              ✏️
                            </button>
                            <button className="btn btn-danger" style={{ padding: '4px 8px', fontSize: '0.75rem', minWidth: 0 }} onClick={() => onDeleteItem(item.id!)}>✕</button>
                          </div>
                        </>
                      )}
                    </div>
                  ))}
                </div>
              </div>
            );
          })}
        </div>
      ) : (
        <div className="empty-state">
          <div className="empty-state-icon">🧾</div>
          <p>Nenhuma compra registrada no histórico. Use o botão acima para registrar uma nova compra por imagem ou nota fiscal!</p>
        </div>
      )}

      {/* MODAL: ESCANEAR NOTA FISCAL (OCR + GEMINI) */}
      {isNfceModalOpen && (
        <div className="modal-overlay" onClick={closeNfceModal}>
          <div className="modal-content" onClick={(e) => e.stopPropagation()} style={{ maxWidth: 450, width: '95%' }}>
            <div className="modal-handle" />
            <h3 style={{ marginBottom: 'var(--space-md)' }}>📸 Registrar Compra por Foto/Nota</h3>

            {ocrLoading ? (
              <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', gap: 'var(--space-md)', padding: 'var(--space-lg) 0' }}>
                <div className="skeleton" style={{ width: 80, height: 80, borderRadius: '50%' }} />
                <span style={{ fontWeight: '600', color: 'var(--accent-primary)' }}>Processando cupom com Gemini...</span>
                <span style={{ fontSize: '0.85rem', color: 'var(--text-secondary)', textAlign: 'center' }}>
                  Aguarde enquanto o Gemini Flash lê e categoriza os itens.
                </span>
              </div>
            ) : nfceItems.length > 0 ? (
              <div className="flex flex-col gap-md" style={{ maxHeight: '75vh', overflowY: 'auto', paddingRight: '4px' }}>
                <h4 style={{ margin: 0 }}>📋 Confirmar e Editar Itens</h4>

                <div>
                  <label className="form-label" style={{ fontSize: '0.85rem' }}>Data da Compra</label>
                  <input type="date" value={purchaseDate} onChange={(e) => setPurchaseDate(e.target.value)} style={{ padding: '8px', width: '100%', fontSize: '0.9rem' }} />
                </div>

                <div className="flex flex-col gap-sm" style={{ maxHeight: '35vh', overflowY: 'auto', border: '1px solid rgba(255,255,255,0.08)', borderRadius: 'var(--border-radius-md)', padding: '8px' }}>
                  {nfceItems.map((item, idx) => (
                    <div
                      key={idx}
                      className="flex flex-col gap-xs"
                      style={{
                        borderBottom: '1px solid rgba(255,255,255,0.05)',
                        paddingBottom: '8px',
                        marginBottom: '8px',
                        border: item.requiresManualReview ? '1px solid var(--accent-danger)' : 'none',
                        padding: item.requiresManualReview ? '8px' : '0',
                        borderRadius: item.requiresManualReview ? 'var(--border-radius-sm)' : '0',
                        background: item.requiresManualReview ? 'rgba(239, 68, 68, 0.05)' : 'transparent'
                      }}
                    >
                      {item.requiresManualReview && (
                        <div style={{ fontSize: '0.75rem', color: 'var(--accent-danger)', fontWeight: 'bold', marginBottom: '4px' }}>
                          ⚠️ Revisão manual obrigatória: quantidade ou unidade inválida
                        </div>
                      )}
                      <div className="flex items-center gap-sm">
                        <input
                          type="checkbox"
                          checked={!!selectedNfceItems[idx]}
                          onChange={() => {
                            const nextChecks = { ...selectedNfceItems, [idx]: !selectedNfceItems[idx] };
                            setSelectedNfceItems(nextChecks);
                            const newTotal = nfceItems.reduce((sum, it, i) => {
                              if (!nextChecks[i]) return sum;
                              return sum + (parseFloat(String(it.price).replace(',', '.')) || 0) * (parseFloat(String(it.quantity).replace(',', '.')) || 0);
                            }, 0);
                            setNfceTotal(newTotal);
                          }}
                          style={{ transform: 'scale(1.1)' }}
                        />
                        <input
                          type="text"
                          value={item.name}
                          onChange={(e) => {
                            const updated = [...nfceItems];
                            updated[idx].name = e.target.value;
                            setNfceItems(updated);
                          }}
                          placeholder="Nome do produto"
                          style={{ flex: 1, padding: '4px 8px', fontSize: '0.85rem' }}
                        />
                      </div>
                      {item.mappedFrom && (
                        <div style={{ fontSize: '0.75rem', color: 'var(--accent-success)', paddingLeft: '24px', fontWeight: '600', marginTop: '-2px', marginBottom: '4px' }}>
                          ✨ Mapeado de: {item.mappedFrom}
                        </div>
                      )}

                      <div className="grid grid-3" style={{ gap: '6px', paddingLeft: '24px' }}>
                        <div>
                          <label style={{ fontSize: '0.7rem', color: 'var(--text-secondary)' }}>Qtd</label>
                          <input
                            type="text"
                            inputMode="decimal"
                            value={item.quantity}
                            onChange={(e) => {
                              const updated = [...nfceItems];
                              updated[idx].quantity = e.target.value;
                              setNfceItems(updated);
                              const newTotal = updated.reduce((sum, it, i) => {
                                if (!selectedNfceItems[i]) return sum;
                                return sum + (parseFloat(String(it.price).replace(',', '.')) || 0) * (parseFloat(String(it.quantity).replace(',', '.')) || 0);
                              }, 0);
                              setNfceTotal(newTotal);
                            }}
                            style={{ padding: '4px 6px', fontSize: '0.8rem' }}
                          />
                        </div>
                        <div>
                          <label style={{ fontSize: '0.7rem', color: 'var(--text-secondary)' }}>Unidade</label>
                          <input
                            type="text"
                            value={item.unit}
                            onChange={(e) => {
                              const updated = [...nfceItems];
                              updated[idx].unit = e.target.value;
                              setNfceItems(updated);
                            }}
                            style={{ padding: '4px 6px', fontSize: '0.8rem' }}
                          />
                        </div>
                        <div>
                          <label style={{ fontSize: '0.7rem', color: 'var(--text-secondary)' }}>Preço Un.</label>
                          <input
                            type="text"
                            inputMode="decimal"
                            value={item.price}
                            onChange={(e) => {
                              const updated = [...nfceItems];
                              updated[idx].price = e.target.value;
                              setNfceItems(updated);
                              const newTotal = updated.reduce((sum, it, i) => {
                                if (!selectedNfceItems[i]) return sum;
                                return sum + (parseFloat(String(it.price).replace(',', '.')) || 0) * (parseFloat(String(it.quantity).replace(',', '.')) || 0);
                              }, 0);
                              setNfceTotal(newTotal);
                            }}
                            style={{ padding: '4px 6px', fontSize: '0.8rem' }}
                          />
                        </div>
                      </div>
                    </div>
                  ))}
                </div>

                <div className="flex justify-between items-center" style={{ padding: '8px 0', borderTop: '1px solid rgba(255,255,255,0.1)' }}>
                  <strong style={{ fontSize: '1rem' }}>Total Selecionado:</strong>
                  <strong style={{ color: 'var(--accent-success)', fontSize: '1.2rem' }}>R$ {nfceTotal.toFixed(2).replace('.', ',')}</strong>
                </div>

                <div className="flex gap-md" style={{ marginTop: 'var(--space-sm)' }}>
                  <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={closeNfceModal}>Cancelar</button>
                  <button type="button" className="btn btn-primary" style={{ flex: 1 }} onClick={handleConfirmNfceImport} disabled={isNfceLoading}>
                    {isNfceLoading ? 'Importando...' : 'Confirmar Importação'}
                  </button>
                </div>
              </div>
            ) : (
              <div className="flex flex-col gap-md">
                <p style={{ fontSize: '0.85rem', color: 'var(--text-secondary)' }}>
                  Tire uma foto do cupom de compras ou selecione um arquivo de imagem para extrair os itens e preços de forma automatizada com Gemini.
                </p>

                <label className="btn btn-primary" style={{ display: 'flex', width: '100%', padding: 'var(--space-md)', justifyContent: 'center', cursor: 'pointer', gap: 'var(--space-sm)', fontSize: '0.95rem', alignItems: 'center' }}>
                  📷 Tirar Foto / Selecionar Imagem
                  <input type="file" accept="image/*" capture="environment" onChange={handleOcrUpload} style={{ display: 'none' }} />
                </label>

                <div className="flex gap-md" style={{ marginTop: 'var(--space-sm)' }}>
                  <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={closeNfceModal}>Cancelar</button>
                </div>
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
