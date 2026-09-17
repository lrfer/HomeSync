import { useState, useEffect } from 'react';
import { pantryApi } from '../services/api';
import { getLocalPantry, setLocalPantry } from '../services/offlineSync';
import { PantryItem } from '../types';
import { getErrorMessage } from '../utils/getErrorMessage';
import { useSnackbar } from '../context/SnackbarContext';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { PantryItemForm } from '../components/pantry/PantryItemForm';
import { PantryStockList } from '../components/pantry/PantryStockList';
import { useOfflineList } from '../hooks/useOfflineList';
import { ActionRow, Button, Dialog, PageHeader } from '../components/ui';
import { useTranslation } from 'react-i18next';

interface PantryPageProps {
  profileId: string | null;
}

const SEVEN_DAYS_MS = 7 * 24 * 60 * 60 * 1000;

export default function PantryPage({ profileId }: PantryPageProps) {
  const { showSnackbar } = useSnackbar();
  const { t } = useTranslation(['pantry', 'common']);
  const [confirmState, setConfirmState] = useState<{ title: string; message: string; onConfirm: () => void } | null>(null);
  const [showAddForm, setShowAddForm] = useState(false);
  const [showStock, setShowStock] = useState(false);
  const [isOcrModalOpen, setIsOcrModalOpen] = useState(false);
  const [ocrLoading, setOcrLoading] = useState(false);
  const [initialFormValues, setInitialFormValues] = useState<Partial<PantryItem> | null>(null);
  // Item em edição (correção de macros). null = formulário em modo de adição (R22-F1).
  const [editingItem, setEditingItem] = useState<PantryItem | null>(null);

  const { data: items, loading, reload: loadPantry } = useOfflineList<PantryItem>(
    pantryApi.getAll,
    getLocalPantry,
    setLocalPantry,
    'pantry-sync-updated',
    [profileId]
  );

  const [expiringItems, setExpiringItems] = useState<PantryItem[]>([]);

  // Deriva os itens expirando (≤7 dias) da dispensa já carregada, em vez de refazer
  // um fetch a cada mudança de `items` (R22-P3). Date.now() fica no efeito (é impuro em render).
  useEffect(() => {
    const now = Date.now();
    setExpiringItems(items.filter(i => i.expirationDate && new Date(i.expirationDate).getTime() - now < SEVEN_DAYS_MS));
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
        setEditingItem(null);
        setInitialFormValues(initialVals);
        setShowAddForm(true);
        setIsOcrModalOpen(false);
        showSnackbar(t('page.ocrSuccess'), 'success');
      } else {
        showSnackbar(t('page.ocrWarning'), 'warning');
      }
    } catch (err: unknown) {
      showSnackbar(t('page.ocrError') + getErrorMessage(err), 'error');
    }
    setOcrLoading(false);
    e.target.value = '';
  }

  async function handleFormSubmit(payload: PantryItem) {
    payload.profileId = profileId || undefined;
    try {
      if (editingItem?.id) {
        // Correção de macros: atualiza o item existente (preserva id/OCC/profileId),
        // em vez de criar uma duplicata na dispensa (R22-F1).
        await pantryApi.update(editingItem.id, { ...editingItem, ...payload, id: editingItem.id });
      } else {
        await pantryApi.create(payload);
      }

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
      setEditingItem(null);
    } catch (err: unknown) {
      showSnackbar(t('page.addError') + getErrorMessage(err), 'error');
    }
  }

  function handleDelete(id: string) {
    setConfirmState({
      title: t('page.deleteTitle'),
      message: t('page.deleteMsg'),
      onConfirm: async () => {
        setConfirmState(null);
        try {
          await pantryApi.delete(id);
          loadPantry();
        } catch (err: unknown) {
          showSnackbar(t('page.deleteError') + getErrorMessage(err), 'error');
        }
      },
    });
  }

  async function handleUpdateQty(item: PantryItem, change: number) {
    if (!item.id) return;
    const nextQty = Math.max(0, item.quantity + change);
    if (nextQty === 0) {
      setConfirmState({
        title: t('page.removeTitle'),
        message: t('page.removeMsg', { name: item.name }),
        onConfirm: async () => {
          setConfirmState(null);
          try {
            await pantryApi.delete(item.id!);
            loadPantry();
          } catch (err: unknown) {
            showSnackbar(t('page.removeError') + getErrorMessage(err), 'error');
          }
        },
      });
    } else {
      try {
        await pantryApi.update(item.id, { ...item, quantity: nextQty });
        loadPantry();
      } catch (err: unknown) {
        showSnackbar(t('page.updateError') + getErrorMessage(err), 'error');
      }
    }
  }

  const handleCorrectMacros = (item: PantryItem) => {
    const initialVals: Partial<PantryItem> = {
      name: item.name,
      quantity: item.quantity,
      price: item.price ?? null,
      expirationDate: item.expirationDate ?? null,
      barcode: item.barcode || '',
      unit: item.unit,
      matchPatterns: item.matchPatterns || [],
      type: item.type,
      macrosPer100: item.macrosPer100,
      isGenericMacros: false
    };
    setEditingItem(item);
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

      <PageHeader title={t('page.title')} />

      <ActionRow className="mb-lg">
        <Button variant="secondary" onClick={() => setIsOcrModalOpen(true)}>
          {t('page.photoAdd')}
        </Button>
        <Button
          variant="primary"
          onClick={() => {
            setInitialFormValues(null);
            setEditingItem(null);
            setShowAddForm(!showAddForm);
          }}
        >
          {showAddForm ? t('page.close') : t('page.newItem')}
        </Button>
        <Button variant="secondary" onClick={() => setShowStock(!showStock)}>
          {showStock ? t('page.hideStock') : t('page.showStock')}
        </Button>
      </ActionRow>

      {/* Alertas de Vencimento */}
      {expiringItems.length > 0 && (
        <div className="notice notice--danger mb-lg">
          <h3 className="mb-xs text-md">{t('page.wasteAlertTitle')}</h3>
          <p className="mb-sm">{t('page.wasteAlertMsg')}</p>
          <ul style={{ paddingLeft: 'var(--space-md)', margin: 0 }}>
            {expiringItems.map(item => (
              <li key={item.id}>
                <strong>{item.name}</strong> - {t('page.expiresIn')} {item.expirationDate ? new Date(item.expirationDate).toLocaleDateString() : ''} ({t('page.qty')} {item.quantity} {item.unit})
              </li>
            ))}
          </ul>
        </div>
      )}

      <div className={`${showAddForm ? 'grid grid-2' : ''} u-gap-lg u-items-start`}>
        {/* Adicionar novo item */}
        {showAddForm && (
          <div className="glass-card p-md">
            <h3>{t('page.formTitle')}</h3>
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
      <Dialog
        open={isOcrModalOpen}
        onClose={() => setIsOcrModalOpen(false)}
        title={t('page.ocrModalTitle')}
        variant="center"
        disableDismiss={ocrLoading}
        footer={!ocrLoading ? (
          <div className="action-row">
            <Button type="button" variant="secondary" onClick={() => setIsOcrModalOpen(false)}>
              {t('common:action.cancel')}
            </Button>
          </div>
        ) : undefined}
      >
        {ocrLoading ? (
          <div className="loading-block">
            <div className="skeleton loading-block-spinner" />
            <span className="font-semibold text-accent">{t('page.processing')}</span>
            <span className="text-sm text-secondary">{t('page.waitGemini')}</span>
          </div>
        ) : (
          <div className="stack stack--md">
            <p className="text-sm text-secondary m-0">{t('page.ocrDescription')}</p>
            <label className="btn btn-primary btn-lg file-button w-full">
              {t('page.takePhotoBtn')}
              <input type="file" accept="image/*" capture="environment" onChange={handleOcrUpload} />
            </label>
          </div>
        )}
      </Dialog>
    </div>
  );
}
