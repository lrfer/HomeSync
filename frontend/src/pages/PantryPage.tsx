import { useState, useEffect } from 'react';
import { pantryApi } from '../services/api';
import { isOnline, getLocalPantry, setLocalPantry } from '../services/offlineSync';
import { PantryItem } from '../types';
import { useSnackbar } from '../context/SnackbarContext';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { AutocompleteInput } from '../components/AutocompleteInput';

interface PantryPageProps {
  profileId: string | null;
}

export default function PantryPage({ profileId }: PantryPageProps) {
  const { showSnackbar } = useSnackbar();
  const [confirmState, setConfirmState] = useState<{ title: string; message: string; onConfirm: () => void } | null>(null);
  const [items, setItems] = useState<PantryItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [expiringItems, setExpiringItems] = useState<PantryItem[]>([]);
  
  // Novo item form
  const [name, setName] = useState('');
  const [quantity, setQuantity] = useState('');
  const [unit, setUnit] = useState('g');
  const [expirationDate, setExpirationDate] = useState('');
  const [price, setPrice] = useState('');
  const [calories, setCalories] = useState('');
  const [carbs, setCarbs] = useState('');
  const [proteins, setProteins] = useState('');
  const [fats, setFats] = useState('');
  const [barcode, setBarcode] = useState('');
  const [matchPatternsInput, setMatchPatternsInput] = useState('');
  const [type, setType] = useState<'Food' | 'Hygiene' | 'Cleaning' | 'Others'>('Food');
  const [selectedTypeTab, setSelectedTypeTab] = useState<'Food' | 'Hygiene' | 'Cleaning' | 'Others'>('Food');
  const [showMacros, setShowMacros] = useState(false);
  const [showAddForm, setShowAddForm] = useState(false);
  const [isOcrModalOpen, setIsOcrModalOpen] = useState(false);
  const [ocrLoading, setOcrLoading] = useState(false);
  const [isGenericMacros, setIsGenericMacros] = useState(false);

  useEffect(() => {
    loadPantry();
    const handleSync = () => {
      loadPantry();
    };
    window.addEventListener('pantry-sync-updated', handleSync);
    return () => {
      window.removeEventListener('pantry-sync-updated', handleSync);
    };
  }, [profileId]);

  async function loadPantry() {
    setLoading(true);
    try {
      if (isOnline()) {
        const data = await pantryApi.getAll();
        setItems(data || []);
        await setLocalPantry(data || []);

        const expiring = await pantryApi.getExpiring(7); // próximos 7 dias
        setExpiringItems(expiring || []);
      } else {
        const cached = await getLocalPantry();
        setItems(cached || []);
      }
    } catch (err) {
      console.error(err);
      try {
        const cached = await getLocalPantry();
        setItems(cached || []);
      } catch (cacheErr) {
        console.error(cacheErr);
      }
    }
    setLoading(false);
  }

  async function handleOcrUpload(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (!file) return;

    setOcrLoading(true);
    try {
      const result = await pantryApi.parseProductOcr(file);
      if (result.success && result.data) {
        const data = result.data;
        setName(data.name || '');
        setBarcode(data.barcode || '');
        setUnit(data.unit || 'g');
        setMatchPatternsInput(data.matchPatterns ? data.matchPatterns.join(', ') : '');
        if (data.macros) {
          setCalories(String(data.macros.calories || ''));
          setCarbs(String(data.macros.carbs || ''));
          setProteins(String(data.macros.protein || ''));
          setFats(String(data.macros.fat || ''));
          setShowMacros(true);
        }
        setShowAddForm(true);
        setIsOcrModalOpen(false);
        showSnackbar('Tabela nutricional / produto processado com sucesso! Revise os dados no formulário.', 'success');
      } else {
        showSnackbar('Não foi possível extrair dados nutricionais da imagem.', 'warning');
      }
    } catch (err: any) {
      showSnackbar('Erro ao processar imagem do produto: ' + err.message, 'error');
    }
    setOcrLoading(false);
  }

  async function handleBarcodeBlur() {
    if (!barcode.trim()) return;
    try {
      const result = await pantryApi.lookupNutrition(barcode.trim(), name.trim());
      if (result) {
        if (result.name && !name) setName(result.name);
        setCalories(String(result.calories || ''));
        setCarbs(String(result.carbs || ''));
        setProteins(String(result.proteins || ''));
        setFats(String(result.fats || ''));
        setIsGenericMacros(result.isGeneric);
        setShowMacros(true);
        if (result.source !== 'GenericFallback') {
          showSnackbar(`Macronutrientes importados via ${result.source}!`, 'success');
        } else {
          showSnackbar('Usando macros estimados genéricos. Fotografar rótulo se desejar precisão.', 'info');
        }
      }
    } catch (err: any) {
      console.error('Erro ao consultar macros:', err);
    }
  }

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (!name || !quantity) return;

    const payload: PantryItem = {
      name: name.trim(),
      quantity: parseFloat(quantity),
      unit,
      expirationDate: expirationDate || null,
      price: price ? parseFloat(price) : null,
      barcode: barcode.trim() || undefined,
      matchPatterns: matchPatternsInput ? matchPatternsInput.split(',').map(x => x.trim().toLowerCase()).filter(Boolean) : [],
      type: type,
      macrosPer100: showMacros ? {
        calories: parseFloat(calories) || 0,
        carbs: parseFloat(carbs) || 0,
        fats: parseFloat(fats) || 0,
        proteins: parseFloat(proteins) || 0
      } : undefined,
      isGenericMacros: type === 'Food' ? isGenericMacros : false,
      profileId: profileId || undefined
    };

    try {
      await pantryApi.create(payload);

      // Crowdsource product to the global PostgreSQL catalog
      if (type === 'Food' && barcode.trim() && showMacros && !isGenericMacros) {
        try {
          await pantryApi.crowdsource({
            barcode: barcode.trim(),
            name: name.trim(),
            brand: 'Importado',
            calories: parseFloat(calories) || 0,
            carbs: parseFloat(carbs) || 0,
            proteins: parseFloat(proteins) || 0,
            fats: parseFloat(fats) || 0,
            fiber: 0,
            sodium: 0
          });
        } catch (crowdErr) {
          console.warn('Erro ao compartilhar tabela nutricional globalmente:', crowdErr);
        }
      }

      loadPantry();
      
      // Reset form
      setName('');
      setQuantity('');
      setExpirationDate('');
      setPrice('');
      setCalories('');
      setCarbs('');
      setProteins('');
      setFats('');
      setBarcode('');
      setMatchPatternsInput('');
      setType('Food');
      setShowMacros(false);
      setIsGenericMacros(false);
      setShowAddForm(false);
    } catch (err: any) {
      showSnackbar('Erro ao adicionar item: ' + err.message, 'error');
    }
  }

  function handleDelete(id: string) {
    setConfirmState({
      title: 'Excluir item',
      message: 'Excluir este item da dispensa?',
      onConfirm: async () => {
        setConfirmState(null);
        try {
          await pantryApi.delete(id);
          loadPantry();
        } catch (err: any) {
          showSnackbar('Erro ao deletar item: ' + err.message, 'error');
        }
      },
    });
  }

  async function handleUpdateQty(item: PantryItem, change: number) {
    if (!item.id) return;
    const nextQty = Math.max(0, item.quantity + change);
    if (nextQty === 0) {
      setConfirmState({
        title: 'Remover item',
        message: `Deseja remover ${item.name} da dispensa?`,
        onConfirm: async () => {
          setConfirmState(null);
          try {
            await pantryApi.delete(item.id!);
            loadPantry();
          } catch (err: any) {
            showSnackbar('Erro ao remover: ' + err.message, 'error');
          }
        },
      });
    } else {
      try {
        await pantryApi.update(item.id, { ...item, quantity: nextQty });
        loadPantry();
      } catch (err: any) {
        showSnackbar('Erro ao atualizar: ' + err.message, 'error');
      }
    }
  }

  return (
    <div>
      {confirmState && (
        <ConfirmDialog
          title={confirmState.title}
          message={confirmState.message}
          danger
          onConfirm={confirmState.onConfirm}
          onCancel={() => setConfirmState(null)}
        />
      )}
      <div className="flex justify-between items-center" style={{ marginBottom: 'var(--space-lg)', flexWrap: 'wrap', gap: 'var(--space-sm)' }}>
        <h1 className="section-title" style={{ margin: 0 }}>
          <span className="text-gradient">Dispensa & Desperdício</span>
        </h1>
        <div className="flex gap-xs">
          <button 
            className="btn btn-secondary"
            onClick={() => {
              setIsOcrModalOpen(true);
            }}
          >
            📸 Cadastrar por Foto
          </button>
          <button 
            className="btn btn-primary"
            onClick={() => setShowAddForm(!showAddForm)}
          >
            {showAddForm ? '✕ Fechar' : '＋ Novo Item'}
          </button>
        </div>
      </div>

      {/* Alertas de Vencimento */}
      {expiringItems.length > 0 && (
        <div className="glass-card" style={{ borderLeft: '4px solid var(--accent-danger)', padding: 'var(--space-md)', marginBottom: 'var(--space-lg)' }}>
          <h3 style={{ color: 'var(--accent-danger)', marginBottom: 'var(--space-sm)' }}>⚠️ Alerta de Desperdício!</h3>
          <p style={{ fontSize: '0.9rem', marginBottom: 'var(--space-sm)' }}>Os seguintes itens vencem nos próximos 7 dias:</p>
          <ul style={{ paddingLeft: 'var(--space-md)' }}>
            {expiringItems.map(item => (
              <li key={item.id} style={{ fontSize: '0.9rem', margin: '4px 0' }}>
                <strong>{item.name}</strong> - vence em {item.expirationDate ? new Date(item.expirationDate).toLocaleDateString('pt-BR') : ''} (Qtd: {item.quantity} {item.unit})
              </li>
            ))}
          </ul>
        </div>
      )}

      <div className={showAddForm ? "grid grid-2" : ""} style={{ gap: 'var(--space-lg)', alignItems: 'start' }}>
        {/* Adicionar novo item */}
        {showAddForm && (
          <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
            <h3>＋ Novo Item na Dispensa</h3>
            <form onSubmit={handleSubmit} className="flex flex-col gap-sm" style={{ marginTop: 'var(--space-md)' }}>
              <div>
                <label className="form-label">Nome do Produto</label>
                <AutocompleteInput
                  value={name}
                  onChange={setName}
                  onSelectSuggestion={(selectedName, predictedUnit) => {
                    setName(selectedName);
                    if (predictedUnit) {
                      if (predictedUnit === 'un') {
                        setUnit('unidade');
                      } else {
                        setUnit(predictedUnit);
                      }
                    }
                  }}
                  placeholder="Ex: Leite Integral"
                  context="pantry"
                  required
                />
              </div>

              <div className="grid grid-3" style={{ gap: 'var(--space-sm)' }}>
                <div>
                  <label className="form-label">Quantidade</label>
                  <input type="number" placeholder="Ex: 500" value={quantity} onChange={(e) => setQuantity(e.target.value)} required />
                </div>
                <div>
                  <label className="form-label">Unidade</label>
                  <select value={unit} onChange={(e) => setUnit(e.target.value)}>
                    <option value="g">g</option>
                    <option value="ml">ml</option>
                    <option value="unidade">unidade(s)</option>
                    <option value="kg">kg</option>
                    <option value="L">L</option>
                  </select>
                </div>
                <div>
                  <label className="form-label">Tipo de Item</label>
                  <select value={type} onChange={(e) => setType(e.target.value as any)}>
                    <option value="Food">Alimento</option>
                    <option value="Hygiene">Higiene</option>
                    <option value="Cleaning">Limpeza</option>
                    <option value="Others">Outros</option>
                  </select>
                </div>
              </div>

              <div className="grid grid-2" style={{ gap: 'var(--space-sm)' }}>
                <div>
                  <label className="form-label">Validade</label>
                  <input type="date" value={expirationDate} onChange={(e) => setExpirationDate(e.target.value)} />
                </div>
                <div>
                  <label className="form-label">Preço Pago (R$)</label>
                  <input type="number" step="0.01" placeholder="Ex: 5.50" value={price} onChange={(e) => setPrice(e.target.value)} />
                </div>
              </div>

              <div className="grid grid-2" style={{ gap: 'var(--space-sm)' }}>
                <div>
                  <label className="form-label">Código de Barras</label>
                  <input type="text" placeholder="Ex: 7891234567890" value={barcode} onChange={(e) => setBarcode(e.target.value)} onBlur={handleBarcodeBlur} />
                </div>
                <div>
                  <label className="form-label">Palavras-chave Mapeamento (Nota)</label>
                  <input type="text" placeholder="Ex: acai tropical, mix balde" value={matchPatternsInput} onChange={(e) => setMatchPatternsInput(e.target.value)} />
                </div>
              </div>

              <div>
                <button type="button" className="btn btn-secondary" style={{ fontSize: '0.8rem', padding: '4px 8px' }} onClick={() => setShowMacros(!showMacros)}>
                  {showMacros ? 'Ocultar Macros' : 'Informar Macros (Opcional)'}
                </button>

                {showMacros && (
                  <div className="grid grid-4" style={{ gap: 'var(--space-xs)', marginTop: 'var(--space-sm)' }}>
                    <div>
                      <label className="form-label" style={{ fontSize: '0.75rem' }}>kcal (100g)</label>
                      <input type="number" value={calories} onChange={(e) => setCalories(e.target.value)} />
                    </div>
                    <div>
                      <label className="form-label" style={{ fontSize: '0.75rem' }}>Carb (g)</label>
                      <input type="number" value={carbs} onChange={(e) => setCarbs(e.target.value)} />
                    </div>
                    <div>
                      <label className="form-label" style={{ fontSize: '0.75rem' }}>Prot (g)</label>
                      <input type="number" value={proteins} onChange={(e) => setProteins(e.target.value)} />
                    </div>
                    <div>
                      <label className="form-label" style={{ fontSize: '0.75rem' }}>Fat (g)</label>
                      <input type="number" value={fats} onChange={(e) => setFats(e.target.value)} />
                    </div>
                  </div>
                )}
              </div>

              <button type="submit" className="btn btn-primary" style={{ marginTop: 'var(--space-xs)' }}>
                Adicionar à Dispensa
              </button>
            </form>
          </div>
        )}

        {/* Lista de itens */}
        <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
          <h3>Estoque Atual</h3>

          {/* Abas internas para agrupar por tipo */}
          <div style={{ display: 'flex', background: 'var(--bg-secondary)', borderRadius: 'var(--border-radius-md)', padding: '4px', margin: '12px 0', gap: '4px' }}>
            <button className="btn" onClick={() => setSelectedTypeTab('Food')} style={{ flex: 1, fontSize: '0.82rem', padding: '6px', background: selectedTypeTab === 'Food' ? 'var(--bg-tertiary)' : 'transparent', color: selectedTypeTab === 'Food' ? 'var(--accent-primary)' : 'var(--text-secondary)', border: 'none', borderRadius: 'var(--border-radius-sm)', cursor: 'pointer', fontWeight: '600' }}>🍏 Alimentos</button>
            <button className="btn" onClick={() => setSelectedTypeTab('Hygiene')} style={{ flex: 1, fontSize: '0.82rem', padding: '6px', background: selectedTypeTab === 'Hygiene' ? 'var(--bg-tertiary)' : 'transparent', color: selectedTypeTab === 'Hygiene' ? 'var(--accent-primary)' : 'var(--text-secondary)', border: 'none', borderRadius: 'var(--border-radius-sm)', cursor: 'pointer', fontWeight: '600' }}>🧴 Higiene</button>
            <button className="btn" onClick={() => setSelectedTypeTab('Cleaning')} style={{ flex: 1, fontSize: '0.82rem', padding: '6px', background: selectedTypeTab === 'Cleaning' ? 'var(--bg-tertiary)' : 'transparent', color: selectedTypeTab === 'Cleaning' ? 'var(--accent-primary)' : 'var(--text-secondary)', border: 'none', borderRadius: 'var(--border-radius-sm)', cursor: 'pointer', fontWeight: '600' }}>🧼 Limpeza</button>
            <button className="btn" onClick={() => setSelectedTypeTab('Others')} style={{ flex: 1, fontSize: '0.82rem', padding: '6px', background: selectedTypeTab === 'Others' ? 'var(--bg-tertiary)' : 'transparent', color: selectedTypeTab === 'Others' ? 'var(--accent-primary)' : 'var(--text-secondary)', border: 'none', borderRadius: 'var(--border-radius-sm)', cursor: 'pointer', fontWeight: '600' }}>📦 Outros</button>
          </div>

          {loading ? (
            <div className="skeleton" style={{ height: 200, width: '100%', marginTop: 'var(--space-md)' }} />
          ) : items.filter(item => (item.type || 'Food') === selectedTypeTab).length > 0 ? (
            <div style={{ marginTop: 'var(--space-md)' }}>
              {items.filter(item => (item.type || 'Food') === selectedTypeTab).map(item => {
                const isExpiringSoon = item.expirationDate && (new Date(item.expirationDate).getTime() - new Date().getTime() < 3 * 24 * 60 * 60 * 1000);
                return (
                  <div key={item.id} className="flex justify-between items-center" style={{ padding: '10px 0', borderBottom: '1px solid var(--border-color)' }}>
                    <div>
                      <h4 style={{ margin: 0, display: 'flex', alignItems: 'center', gap: '8px', flexWrap: 'wrap' }}>
                        {item.name}
                        {isExpiringSoon && <span style={{ color: 'var(--accent-danger)', fontSize: '0.8rem' }}>⚠️ Próximo ao vencimento!</span>}
                        {item.type === 'Food' && item.isGenericMacros && (
                          <span 
                            style={{ 
                              color: '#d48a08', 
                              background: 'rgba(243, 156, 18, 0.15)',
                              padding: '2px 8px',
                              borderRadius: '4px',
                              border: '1px solid #f39c12',
                              fontSize: '0.78rem',
                              cursor: 'pointer',
                              fontWeight: '600'
                            }}
                            title="Utilizando macros genéricos. Clique para fotografar a tabela nutricional deste produto!"
                            onClick={() => {
                              setBarcode(item.barcode || '');
                              setName(item.name);
                              setIsOcrModalOpen(true);
                            }}
                          >
                            ⚠️ Macros Genéricos (Corrigir)
                          </span>
                        )}
                      </h4>
                      <div style={{ fontSize: '0.85rem', color: 'var(--text-secondary)', marginTop: 4 }}>
                        Quantidade: {item.quantity} {item.unit}
                        {item.price && item.price > 0 && ` | Preço: R$ ${item.price.toFixed(2).replace('.', ',')}`}
                        {item.expirationDate && ` | Validade: ${new Date(item.expirationDate).toLocaleDateString('pt-BR')}`}
                        {item.barcode && ` | EAN: ${item.barcode}`}
                      </div>
                    </div>
                    <div className="flex gap-sm">
                      <button className="btn btn-secondary" style={{ padding: '4px 8px' }} onClick={() => handleUpdateQty(item, -100)}>-100</button>
                      <button className="btn btn-secondary" style={{ padding: '4px 8px' }} onClick={() => handleUpdateQty(item, 100)}>+100</button>
                      <button className="btn btn-danger" style={{ padding: '4px 8px' }} onClick={() => handleDelete(item.id!)}>✕</button>
                    </div>
                  </div>
                );
              })}
            </div>
          ) : (
            <div className="empty-state" style={{ padding: 'var(--space-lg) 0' }}>
              <div className="empty-state-icon">🧊</div>
              <p>Nenhum item desta categoria na dispensa.</p>
            </div>
          )}
        </div>
      </div>

      {/* MODAL: ESCANEAR PRODUTO / TABELA NUTRICIONAL */}
      {isOcrModalOpen && (
        <div className="modal-overlay" onClick={() => setIsOcrModalOpen(false)}>
          <div className="modal-content" onClick={(e) => e.stopPropagation()} style={{ maxWidth: 450, width: '90%' }}>
            <div className="modal-handle" />
            <h3 style={{ marginBottom: 'var(--space-md)' }}>📸 Cadastrar por Tabela Nutricional</h3>
            
            {ocrLoading ? (
              <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', gap: 'var(--space-md)', padding: 'var(--space-lg) 0' }}>
                <div className="skeleton" style={{ width: 80, height: 80, borderRadius: '50%' }} />
                <span style={{ fontWeight: '600', color: 'var(--accent-primary)' }}>Processando imagem com Gemini...</span>
                <span style={{ fontSize: '0.85rem', color: 'var(--text-secondary)', textAlign: 'center' }}>
                  Aguarde enquanto o Gemini lê a tabela e preenche os macronutrientes.
                </span>
              </div>
            ) : (
              <div className="flex flex-col gap-md">
                <p style={{ fontSize: '0.85rem', color: 'var(--text-secondary)' }}>
                  Tire uma foto legível da tabela nutricional ou da embalagem do produto. O Gemini vai preencher automaticamente o nome, macros, unidade de medida e códigos para você.
                </p>

                <label className="btn btn-primary" style={{ display: 'flex', width: '100%', padding: 'var(--space-md)', justifyContent: 'center', cursor: 'pointer', gap: 'var(--space-sm)', fontSize: '0.95rem', alignItems: 'center' }}>
                  📷 Fotografar Tabela / Embalagem
                  <input
                    type="file"
                    accept="image/*"
                    capture="environment"
                    onChange={handleOcrUpload}
                    style={{ display: 'none' }}
                  />
                </label>

                <div className="flex gap-md" style={{ marginTop: 'var(--space-sm)' }}>
                  <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setIsOcrModalOpen(false)}>
                    Cancelar
                  </button>
                </div>
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
