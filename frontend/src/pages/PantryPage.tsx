import { useState, useEffect } from 'react';
import { pantryApi } from '../services/api';
import { getLocalPantry, setLocalPantry } from '../services/offlineSync';
import { PantryItem } from '../types';
import { getErrorMessage } from '../utils/getErrorMessage';
import { useSnackbar } from '../context/SnackbarContext';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { Modal } from '../components/Modal';
import { PantryItemForm } from '../components/pantry/PantryItemForm';
import { PantryStockList } from '../components/pantry/PantryStockList';
import { useOfflineList } from '../hooks/useOfflineList';
import { Button } from '../components/ui';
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
      <div className="u-mb-lg">
        <h1 className="section-title u-margin-0-0-space-md-0">
          <span className="text-gradient">{t('page.title')}</span>
        </h1>
        <div className="flex gap-sm u-flex-wrap">
          <Button
            variant="secondary"
            onClick={() => setIsOcrModalOpen(true)}
            className="u-flex-1 u-white-space-nowrap"
          >
            {t('page.photoAdd')}
          </Button>
          <Button
            variant="primary"
            onClick={() => {
              setInitialFormValues(null);
              setEditingItem(null);
              setShowAddForm(!showAddForm);
            }}
            className="u-flex-1 u-white-space-nowrap"
          >
            {showAddForm ? t('page.close') : t('page.newItem')}
          </Button>
          <Button
            variant="secondary"
            onClick={() => setShowStock(!showStock)}
            className="u-flex-1 u-white-space-nowrap"
          >
            {showStock ? t('page.hideStock') : t('page.showStock')}
          </Button>
        </div>
      </div>

      {/* Alertas de Vencimento */}
      {expiringItems.length > 0 && (
        <div className="glass-card u-p-md u-mb-lg u-border-left-4px-solid-accent-danger">
          <h3 className="u-text-danger u-mb-sm">{t('page.wasteAlertTitle')}</h3>
          <p className="u-text-base u-mb-sm">{t('page.wasteAlertMsg')}</p>
          <ul className="u-padding-left-space-md">
            {expiringItems.map(item => (
              <li key={item.id} className="u-text-base u-margin-4px-0">
                <strong>{item.name}</strong> - {t('page.expiresIn')} {item.expirationDate ? new Date(item.expirationDate).toLocaleDateString() : ''} ({t('page.qty')} {item.quantity} {item.unit})
              </li>
            ))}
          </ul>
        </div>
      )}

      <div className={`${showAddForm ? "grid grid-2" : ""} u-gap-lg u-items-start`}>
        {/* Adicionar novo item */}
        {showAddForm && (
          <div className="glass-card u-p-md">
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
      <Modal isOpen={isOcrModalOpen} onClose={() => setIsOcrModalOpen(false)} title={t('page.ocrModalTitle')}>
        {ocrLoading ? (
          <div className="u-flex u-items-center u-gap-md u-flex-direction-column u-padding-space-lg-0">
            <div className="skeleton u-width-80 u-height-80 u-border-radius-50" />
            <span className="u-font-semibold u-text-accent">{t('page.processing')}</span>
            <span className="u-text-sm u-text-secondary u-text-center">
              {t('page.waitGemini')}
            </span>
          </div>
        ) : (
          <div className="flex flex-col gap-md">
            <p className="u-text-sm u-text-secondary">
              {t('page.ocrDescription')}
            </p>

            <label className="btn btn-primary u-flex u-w-full u-p-md u-justify-center u-gap-sm u-items-center u-cursor-pointer u-font-size-0-95rem">
              {t('page.takePhotoBtn')}
              <input
                type="file"
                accept="image/*"
                capture="environment"
                onChange={handleOcrUpload}
                className="u-display-none"
              />
            </label>

            <div className="flex gap-md u-mt-sm">
              <Button type="button" variant="secondary" className="u-flex-1" onClick={() => setIsOcrModalOpen(false)}>
                {t('common:action.cancel')}
              </Button>
            </div>
          </div>
        )}
      </Modal>
    </div>
  );
}
