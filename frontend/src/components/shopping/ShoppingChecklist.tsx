import { useState, useRef } from 'react';
import { shoppingApi, mealPlanApi } from '../../services/api';
import { ShoppingItem } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';
import { AutocompleteInput } from '../AutocompleteInput';

interface ShoppingChecklistProps {
  filteredItems: ShoppingItem[];
  loading: boolean;
  allTags: string[];
  selectedTag: string;
  onTagChange: (tag: string) => void;
  onToggleCheck: (item: ShoppingItem) => void;
  onDeleteItem: (id: string) => void;
  profileId: string | null;
  selectedListName: string;
  onReload: () => void;
}

export function ShoppingChecklist({
  filteredItems,
  loading,
  allTags,
  selectedTag,
  onTagChange,
  onToggleCheck,
  onDeleteItem,
  profileId,
  selectedListName,
  onReload,
}: ShoppingChecklistProps) {
  const { showSnackbar } = useSnackbar();
  const alert = (msg: string) => showMessage(showSnackbar, msg);

  // Add item form state
  const [isModalOpen, setIsModalOpen] = useState(false);
  const [name, setName] = useState('');
  const [quantity, setQuantity] = useState('1');
  const [unit, setUnit] = useState('un');
  const [price, setPrice] = useState('');
  const [tagsInput, setTagsInput] = useState('geral');
  const [lastPriceHint, setLastPriceHint] = useState<number | null>(null);
  const [showFinancialDetails, setShowFinancialDetails] = useState(false);
  const nameInputRef = useRef<HTMLInputElement>(null);

  // Import from meal plan state
  const [isImportModalOpen, setIsImportModalOpen] = useState(false);
  const [importDate, setImportDate] = useState(() => {
    const today = new Date();
    const diff = today.getDate() - today.getDay();
    const start = new Date(today.setDate(diff));
    return start.toISOString().split('T')[0];
  });
  const [importing, setImporting] = useState(false);

  async function handleNameBlur() {
    if (!name.trim()) return;
    try {
      const priceVal = await shoppingApi.getLastPrice(name);
      setLastPriceHint(priceVal !== null && priceVal > 0 ? priceVal : null);
    } catch {
      setLastPriceHint(null);
    }
  }

  async function handleAddItem(e: React.FormEvent) {
    e.preventDefault();
    if (!name.trim()) return;

    const payload: ShoppingItem = {
      name: name.trim().toLowerCase(),
      quantity: parseFloat(String(quantity).replace(',', '.')) || 1,
      unit,
      price: price ? parseFloat(String(price).replace(',', '.')) : null,
      isChecked: false,
      tags: tagsInput ? tagsInput.split(',').map(t => t.trim().toLowerCase()).filter(Boolean) : ['geral'],
      profileId: profileId || undefined,
      listName: selectedListName
    };

    try {
      await shoppingApi.create(payload);
      alert('Item adicionado com sucesso!');
      setName('');
      setQuantity('1');
      setUnit('un');
      setPrice('');
      setLastPriceHint(null);
      setShowFinancialDetails(false);
      setTimeout(() => { nameInputRef.current?.focus(); }, 50);
      onReload();
    } catch (err: any) {
      alert('Erro ao salvar item: ' + err.message);
    }
  }

  async function handleImportFromMealPlan() {
    setImporting(true);
    try {
      const shoppingListRaw = await mealPlanApi.getShoppingList(importDate);
      if (!shoppingListRaw || shoppingListRaw.length === 0) {
        alert('Nenhum ingrediente em falta no planejamento desta semana!');
        setImporting(false);
        setIsImportModalOpen(false);
        return;
      }

      const itemsToCreate = shoppingListRaw.map(x => ({
        name: x.name,
        quantity: x.needed,
        unit: x.unit,
        price: x.estimatedCost > 0 ? (x.estimatedCost / x.needed) : null,
        isChecked: false,
        tags: ['alimentação', 'planejado'],
        profileId: profileId || undefined,
        listName: selectedListName
      }));

      await shoppingApi.createBatch(itemsToCreate);
      setIsImportModalOpen(false);
      onReload();
      alert('Lista de compras semanal importada com sucesso!');
    } catch (err: any) {
      alert('Erro ao importar lista de compras: ' + err.message);
    }
    setImporting(false);
  }

  return (
    <div>
      {/* Tag filter + action buttons */}
      <div className="flex justify-between items-center" style={{ marginBottom: 'var(--space-md)', flexWrap: 'wrap', gap: 'var(--space-sm)' }}>
        <div className="flex gap-xs" style={{ overflowX: 'auto', paddingBottom: 4, maxWidth: '100%', scrollbarWidth: 'none' }}>
          <button
            className={`tag ${!selectedTag ? 'tag-category' : ''}`}
            style={{ padding: '4px 10px', fontSize: '0.75rem', cursor: 'pointer' }}
            onClick={() => onTagChange('')}
          >
            Todas
          </button>
          {allTags.map(tag => (
            <button
              key={tag}
              className={`tag ${selectedTag === tag ? 'tag-category' : ''}`}
              style={{ padding: '4px 10px', fontSize: '0.75rem', cursor: 'pointer' }}
              onClick={() => onTagChange(tag)}
            >
              {tag}
            </button>
          ))}
        </div>

        <div className="flex gap-xs">
          <button className="btn btn-secondary" style={{ padding: '6px 12px', fontSize: '0.8rem' }} onClick={() => setIsImportModalOpen(true)}>
            📅 Importar da Semana
          </button>
          <button className="btn btn-primary" style={{ padding: '6px 12px', fontSize: '0.8rem' }} onClick={() => setIsModalOpen(true)}>
            ＋ Novo Item
          </button>
        </div>
      </div>

      {/* Items list */}
      {loading ? (
        <div className="skeleton" style={{ height: 300, width: '100%' }} />
      ) : filteredItems.length > 0 ? (
        <div className="flex flex-col gap-sm">
          {filteredItems.map(item => (
            <div
              key={item.id}
              className="glass-card flex justify-between items-center"
              style={{ padding: 'var(--space-sm) var(--space-md)', borderLeft: '4px solid var(--accent-primary)', transition: 'all 0.2s ease' }}
            >
              <div className="flex items-center gap-md" style={{ flex: 1 }}>
                <input type="checkbox" checked={item.isChecked} onChange={() => onToggleCheck(item)} style={{ transform: 'scale(1.2)', cursor: 'pointer' }} />
                <div>
                  <span style={{ fontWeight: '600', textTransform: 'capitalize' }}>{item.name}</span>
                  <span style={{ marginLeft: 8, color: 'var(--text-secondary)', fontSize: '0.9rem' }}>
                    ({item.quantity} {item.unit})
                  </span>
                  {item.tags?.length > 0 && (
                    <div style={{ display: 'flex', gap: 4, marginTop: 4 }}>
                      {item.tags.map(t => (
                        <span key={t} style={{ fontSize: '0.7rem', background: 'var(--bg-secondary)', padding: '2px 6px', borderRadius: 4, color: 'var(--text-secondary)' }}>
                          #{t}
                        </span>
                      ))}
                    </div>
                  )}
                </div>
              </div>

              <div className="flex items-center gap-md">
                {item.price !== null && item.price !== undefined ? (
                  <span style={{ fontWeight: 'bold', color: 'var(--accent-success)' }}>
                    R$ {item.price.toFixed(2).replace('.', ',')}
                  </span>
                ) : (
                  <span style={{ fontStyle: 'italic', fontSize: '0.8rem', color: 'var(--text-secondary)' }}>
                    Pagar depois
                  </span>
                )}
                <button className="btn btn-danger" style={{ padding: '6px 10px', minWidth: 0 }} onClick={() => onDeleteItem(item.id!)}>✕</button>
              </div>
            </div>
          ))}
        </div>
      ) : (
        <div className="empty-state">
          <div className="empty-state-icon">🛒</div>
          <p>Sua lista de compras está vazia! Adicione novos itens acima ou importe do planejador semanal.</p>
        </div>
      )}

      {/* MODAL: NOVO ITEM */}
      {isModalOpen && (
        <div className="modal-overlay" onClick={() => setIsModalOpen(false)}>
          <div className="modal-content" onClick={(e) => e.stopPropagation()} style={{ maxWidth: 450 }}>
            <div className="modal-handle" />
            <h3 style={{ marginBottom: 'var(--space-md)' }}>＋ Novo Item de Compra</h3>

            <form onSubmit={handleAddItem} className="flex flex-col gap-sm">
              <div>
                <label className="form-label">Nome do Item</label>
                <AutocompleteInput
                  value={name}
                  onChange={setName}
                  onSelectSuggestion={(selectedName, predictedUnit) => {
                    setName(selectedName);
                    if (predictedUnit) setUnit(predictedUnit);
                  }}
                  placeholder="Ex: banana"
                  context="shopping"
                  required
                />
                {lastPriceHint !== null && (
                  <span style={{ fontSize: '0.75rem', color: 'var(--accent-success)', marginTop: 2, display: 'block' }}>
                    💡 Último preço pago sugerido: R$ {lastPriceHint.toFixed(2).replace('.', ',')}
                  </span>
                )}
              </div>

              <div className="grid grid-2" style={{ gap: 'var(--space-sm)' }}>
                <div>
                  <label className="form-label">Quantidade</label>
                  <input type="text" inputMode="decimal" value={quantity} onChange={(e) => setQuantity(e.target.value)} required />
                </div>
                <div>
                  <label className="form-label">Unidade</label>
                  <select value={unit} onChange={(e) => setUnit(e.target.value)}>
                    <option value="un">un (unidade)</option>
                    <option value="g">g</option>
                    <option value="ml">ml</option>
                    <option value="kg">kg (quilograma)</option>
                    <option value="L">L (litro)</option>
                    <option value="colher de sopa">colher(es) de sopa</option>
                    <option value="xícara">xícara(s)</option>
                  </select>
                </div>
              </div>

              <div style={{ display: 'flex', gap: 6, marginTop: -4 }}>
                {['un', 'g', 'ml'].map(u => (
                  <button
                    key={u}
                    type="button"
                    onClick={() => setUnit(u)}
                    style={{
                      padding: '4px 10px',
                      fontSize: '0.75rem',
                      borderRadius: 12,
                      background: unit === u ? 'var(--accent-primary)' : 'var(--bg-secondary)',
                      color: unit === u ? '#fff' : 'var(--text-secondary)',
                      border: '1px solid var(--border-color)',
                      cursor: 'pointer'
                    }}
                  >
                    {u}
                  </button>
                ))}
              </div>

              <div>
                <label className="form-label">Corredor / Categoria</label>
                <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6, marginTop: 4 }}>
                  {['Hortifruti', 'Açougue', 'Laticínios', 'Limpeza', 'Mercearia', 'Padaria', 'Outros'].map(corridor => {
                    const isSelected = tagsInput.toLowerCase() === corridor.toLowerCase();
                    return (
                      <span
                        key={corridor}
                        onClick={() => setTagsInput(corridor.toLowerCase())}
                        style={{
                          fontSize: '0.75rem',
                          padding: '4px 10px',
                          borderRadius: 12,
                          background: isSelected ? 'var(--accent-primary)' : 'var(--bg-secondary)',
                          color: isSelected ? '#fff' : 'var(--text-secondary)',
                          cursor: 'pointer',
                          border: isSelected ? '1px solid var(--accent-primary)' : '1px solid var(--border-color)',
                          transition: 'all 0.2s'
                        }}
                      >
                        {corridor} {isSelected ? '✓' : ''}
                      </span>
                    );
                  })}
                </div>
              </div>

              <div>
                <button
                  type="button"
                  onClick={() => setShowFinancialDetails(!showFinancialDetails)}
                  style={{ background: 'none', border: 'none', color: 'var(--accent-primary)', fontSize: '0.85rem', cursor: 'pointer', padding: '4px 0', fontWeight: '600', display: 'flex', alignItems: 'center', gap: 4 }}
                >
                  {showFinancialDetails ? '− Ocultar Detalhes Financeiros' : '＋ Adicionar Detalhes Financeiros'}
                </button>
                {showFinancialDetails && (
                  <div style={{ marginTop: 8 }}>
                    <label className="form-label">Preço Pago (Opcional - R$)</label>
                    <input type="text" inputMode="decimal" placeholder="Ex: 5,50" value={price} onChange={(e) => setPrice(e.target.value)} style={{ width: '100%', padding: '8px' }} />
                  </div>
                )}
              </div>

              <div className="flex gap-md" style={{ marginTop: 'var(--space-md)' }}>
                <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setIsModalOpen(false)}>Fechar</button>
                <button type="submit" className="btn btn-primary" style={{ flex: 1 }}>Adicionar Item</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* MODAL: IMPORTAR DA SEMANA */}
      {isImportModalOpen && (
        <div className="modal-overlay" onClick={() => setIsImportModalOpen(false)}>
          <div className="modal-content" onClick={(e) => e.stopPropagation()} style={{ maxWidth: 450 }}>
            <div className="modal-handle" />
            <h3 style={{ marginBottom: 'var(--space-md)' }}>📅 Importar Lista da Semana</h3>
            <p style={{ fontSize: '0.85rem', color: 'var(--text-secondary)', marginBottom: 'var(--space-md)' }}>
              Seleciona o início da semana que possui planejamento para importar os ingredientes necessários.
            </p>

            <div className="flex flex-col gap-md">
              <div>
                <label className="form-label">Data de Início da Semana</label>
                <input type="date" value={importDate} onChange={(e) => setImportDate(e.target.value)} />
              </div>

              <div className="flex gap-md">
                <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setIsImportModalOpen(false)}>Cancelar</button>
                <button type="button" className="btn btn-primary" style={{ flex: 1 }} onClick={handleImportFromMealPlan} disabled={importing}>
                  {importing ? 'Importando...' : 'Importar Lista'}
                </button>
              </div>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
