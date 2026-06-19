import { useState, useEffect } from 'react';
import { pantryApi } from '../services/api';
import { isOnline, getLocalPantry, setLocalPantry } from '../services/offlineSync';
import { PantryItem } from '../types';
import { useSnackbar } from '../context/SnackbarContext';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { Modal } from '../components/Modal';
import { PantryItemForm } from '../components/pantry/PantryItemForm';
import { PantryStockList } from '../components/pantry/PantryStockList';
import { useOfflineList } from '../hooks/useOfflineList';

interface PantryPageProps {
  profileId: string | null;
}

export default function PantryPage({ profileId }: PantryPageProps) {
  const { showSnackbar } = useSnackbar();
  const [confirmState, setConfirmState] = useState<{ title: string; message: string; onConfirm: () => void } | null>(null);
  const [expiringItems, setExpiringItems] = useState<PantryItem[]>([]);
  const [showAddForm, setShowAddForm] = useState(false);
  const [showStock, setShowStock] = useState(false);
  const [isOcrModalOpen, setIsOcrModalOpen] = useState(false);
  const [ocrLoading, setOcrLoading] = useState(false);
  const [initialFormValues, setInitialFormValues] = useState<Partial<PantryItem> | null>(null);

  const { data: items, loading, reload: loadPantry } = useOfflineList<PantryItem>(
    pantryApi.getAll,
    getLocalPantry,
    setLocalPantry,
    'pantry-sync-updated',
    [profileId]
  );

  useEffect(() => {
    async function loadExpiring() {
      if (isOnline()) {
        try {
          const expiring = await pantryApi.getExpiring(7);
          setExpiringItems(expiring || []);
        } catch (e) {
          console.error('Erro ao buscar itens expirando:', e);
        }
      }
    }
    loadExpiring();
  }, [items]);

  async function handleOcrUpload(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (!file) return;

    setOcrLoading(true);
    try {
      const result = await pantryApi.parseProductOcr(file);
      if (result.success && result.data) {
        const data = result.data;
        const initialVals: Partial<PantryItem> = {
          name: data.name || '',
          barcode: data.barcode || '',
          unit: data.unit || 'g',
          matchPatterns: data.matchPatterns || [],
          type: 'Food',
          macrosPer100: data.macros ? {
            calories: data.macros.calories || 0,
            carbs: data.macros.carbs || 0,
            proteins: data.macros.protein || 0,
            fats: data.macros.fat || 0
          } : undefined,
          isGenericMacros: false
        };
        setInitialFormValues(initialVals);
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

  async function handleFormSubmit(payload: PantryItem) {
    payload.profileId = profileId || undefined;
    try {
      await pantryApi.create(payload);

      // Crowdsource product to the global PostgreSQL catalog
      if (payload.type === 'Food' && payload.barcode && payload.macrosPer100 && !payload.isGenericMacros) {
        try {
          await pantryApi.crowdsource({
            barcode: payload.barcode,
            name: payload.name,
            brand: 'Importado',
            calories: payload.macrosPer100.calories || 0,
            carbs: payload.macrosPer100.carbs || 0,
            proteins: payload.macrosPer100.proteins || 0,
            fats: payload.macrosPer100.fats || 0,
            fiber: 0,
            sodium: 0
          });
        } catch (crowdErr) {
          console.warn('Erro ao compartilhar tabela nutricional globalmente:', crowdErr);
        }
      }

      loadPantry();
      setShowAddForm(false);
      setInitialFormValues(null);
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

  const handleCorrectMacros = (item: PantryItem) => {
    const initialVals: Partial<PantryItem> = {
      name: item.name,
      barcode: item.barcode || '',
      unit: item.unit,
      matchPatterns: item.matchPatterns || [],
      type: item.type,
      macrosPer100: item.macrosPer100,
      isGenericMacros: false
    };
    setInitialFormValues(initialVals);
    setShowAddForm(true);
  };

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
      <div style={{ marginBottom: 'var(--space-lg)' }}>
        <h1 className="section-title" style={{ margin: '0 0 var(--space-md) 0' }}>
          <span className="text-gradient">Dispensa & Desperdício</span>
        </h1>
        <div className="flex gap-sm" style={{ flexWrap: 'wrap' }}>
          <button 
            className="btn btn-secondary"
            onClick={() => {
              setIsOcrModalOpen(true);
            }}
            style={{ flex: 1, whiteSpace: 'nowrap' }}
          >
            📸 Cadastrar por Foto
          </button>
          <button 
            className="btn btn-primary"
            onClick={() => {
              if (showAddForm) {
                setInitialFormValues(null);
              }
              setShowAddForm(!showAddForm);
            }}
            style={{ flex: 1, whiteSpace: 'nowrap' }}
          >
            {showAddForm ? '✕ Fechar' : '＋ Novo Item'}
          </button>
          <button 
            className="btn btn-secondary"
            onClick={() => setShowStock(!showStock)}
            style={{ flex: 1, whiteSpace: 'nowrap' }}
          >
            {showStock ? '📦 Ocultar Estoque' : '📦 Exibir Estoque'}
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
            <PantryItemForm
              onSubmit={handleFormSubmit}
              initialValues={initialFormValues}
            />
          </div>
        )}

        {/* Lista de itens */}
        {showStock && (
          <PantryStockList
            items={items}
            loading={loading}
            onUpdateQty={handleUpdateQty}
            onDelete={handleDelete}
            onCorrectMacros={handleCorrectMacros}
          />
        )}
      </div>

      {/* MODAL: ESCANEAR PRODUTO / TABELA NUTRICIONAL */}
      <Modal isOpen={isOcrModalOpen} onClose={() => setIsOcrModalOpen(false)} title="📸 Cadastrar por Tabela Nutricional">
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
      </Modal>
    </div>
  );
}
