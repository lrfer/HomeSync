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
import { Button } from '../components/ui';
import { useTranslation } from 'react-i18next';

interface PantryPageProps {
  profileId: string | null;
}

export default function PantryPage({ profileId }: PantryPageProps) {
  const { showSnackbar } = useSnackbar();
  const { t } = useTranslation(['pantry', 'common']);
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
        showSnackbar(t('page.ocrSuccess'), 'success');
      } else {
        showSnackbar(t('page.ocrWarning'), 'warning');
      }
    } catch (err: any) {
      showSnackbar(t('page.ocrError') + err.message, 'error');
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
      showSnackbar(t('page.addError') + err.message, 'error');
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
        } catch (err: any) {
          showSnackbar(t('page.deleteError') + err.message, 'error');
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
          } catch (err: any) {
            showSnackbar(t('page.removeError') + err.message, 'error');
          }
        },
      });
    } else {
      try {
        await pantryApi.update(item.id, { ...item, quantity: nextQty });
        loadPantry();
      } catch (err: any) {
        showSnackbar(t('page.updateError') + err.message, 'error');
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
          <span className="text-gradient">{t('page.title')}</span>
        </h1>
        <div className="flex gap-sm" style={{ flexWrap: 'wrap' }}>
          <Button
            variant="secondary"
            onClick={() => setIsOcrModalOpen(true)}
            style={{ flex: 1, whiteSpace: 'nowrap' }}
          >
            {t('page.photoAdd')}
          </Button>
          <Button
            variant="primary"
            onClick={() => {
              if (showAddForm) setInitialFormValues(null);
              setShowAddForm(!showAddForm);
            }}
            style={{ flex: 1, whiteSpace: 'nowrap' }}
          >
            {showAddForm ? t('page.close') : t('page.newItem')}
          </Button>
          <Button
            variant="secondary"
            onClick={() => setShowStock(!showStock)}
            style={{ flex: 1, whiteSpace: 'nowrap' }}
          >
            {showStock ? t('page.hideStock') : t('page.showStock')}
          </Button>
        </div>
      </div>

      {/* Alertas de Vencimento */}
      {expiringItems.length > 0 && (
        <div className="glass-card" style={{ borderLeft: '4px solid var(--accent-danger)', padding: 'var(--space-md)', marginBottom: 'var(--space-lg)' }}>
          <h3 style={{ color: 'var(--accent-danger)', marginBottom: 'var(--space-sm)' }}>{t('page.wasteAlertTitle')}</h3>
          <p style={{ fontSize: '0.9rem', marginBottom: 'var(--space-sm)' }}>{t('page.wasteAlertMsg')}</p>
          <ul style={{ paddingLeft: 'var(--space-md)' }}>
            {expiringItems.map(item => (
              <li key={item.id} style={{ fontSize: '0.9rem', margin: '4px 0' }}>
                <strong>{item.name}</strong> - {t('page.expiresIn')} {item.expirationDate ? new Date(item.expirationDate).toLocaleDateString() : ''} ({t('page.qty')} {item.quantity} {item.unit})
              </li>
            ))}
          </ul>
        </div>
      )}

      <div className={showAddForm ? "grid grid-2" : ""} style={{ gap: 'var(--space-lg)', alignItems: 'start' }}>
        {/* Adicionar novo item */}
        {showAddForm && (
          <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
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
          <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', gap: 'var(--space-md)', padding: 'var(--space-lg) 0' }}>
            <div className="skeleton" style={{ width: 80, height: 80, borderRadius: '50%' }} />
            <span style={{ fontWeight: '600', color: 'var(--accent-primary)' }}>{t('page.processing')}</span>
            <span style={{ fontSize: '0.85rem', color: 'var(--text-secondary)', textAlign: 'center' }}>
              {t('page.waitGemini')}
            </span>
          </div>
        ) : (
          <div className="flex flex-col gap-md">
            <p style={{ fontSize: '0.85rem', color: 'var(--text-secondary)' }}>
              {t('page.ocrDescription')}
            </p>

            <label className="btn btn-primary" style={{ display: 'flex', width: '100%', padding: 'var(--space-md)', justifyContent: 'center', cursor: 'pointer', gap: 'var(--space-sm)', fontSize: '0.95rem', alignItems: 'center' }}>
              {t('page.takePhotoBtn')}
              <input
                type="file"
                accept="image/*"
                capture="environment"
                onChange={handleOcrUpload}
                style={{ display: 'none' }}
              />
            </label>

            <div className="flex gap-md" style={{ marginTop: 'var(--space-sm)' }}>
              <Button type="button" variant="secondary" style={{ flex: 1 }} onClick={() => setIsOcrModalOpen(false)}>
                {t('common:action.cancel')}
              </Button>
            </div>
          </div>
        )}
      </Modal>
    </div>
  );
}
