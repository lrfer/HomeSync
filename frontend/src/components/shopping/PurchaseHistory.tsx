import { useState } from 'react';
import { shoppingApi } from '../../services/api';
import { ShoppingItem } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';
import { NfceImportModal } from './NfceImportModal';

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

  // History edit state
  const [editingHistoryItemId, setEditingHistoryItemId] = useState<string | null>(null);
  const [editHistoryName, setEditHistoryName] = useState('');
  const [editHistoryQuantity, setEditHistoryQuantity] = useState('');
  const [editHistoryUnit, setEditHistoryUnit] = useState('');
  const [editHistoryPrice, setEditHistoryPrice] = useState('');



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

  const [showHistory, setShowHistory] = useState(false);

  return (
    <div>
      <div className="flex gap-sm" style={{ marginBottom: 'var(--space-md)', flexWrap: 'wrap' }}>
        <button className="btn btn-primary" style={{ flex: 1, whiteSpace: 'nowrap' }} onClick={() => setIsNfceModalOpen(true)}>
          📸 Registrar Compra
        </button>
        <button className="btn btn-secondary" style={{ flex: 1, whiteSpace: 'nowrap' }} onClick={() => setShowHistory(!showHistory)}>
          {showHistory ? '🧾 Ocultar Histórico' : '🧾 Exibir Histórico'}
        </button>
      </div>

      {showHistory && (
        <>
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
        </>
      )}

      <NfceImportModal
        isOpen={isNfceModalOpen}
        onClose={() => setIsNfceModalOpen(false)}
        profileId={profileId}
        selectedListName={selectedListName}
        onReload={onReload}
      />
    </div>
  );
}
