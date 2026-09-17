import React, { useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { useTranslation, Trans } from 'react-i18next';
import { useSnackbar } from '../context/SnackbarContext';
import { PurchaseRecord } from '../types';
import { useReceiptReconciliation, ReconciledItem } from '../hooks/useReceiptReconciliation';
import { shoppingApi } from '../services/api';
import { ActionRow, Button, PageHeader } from '../components/ui';
import { formatCurrency } from '../i18n/format';

const STATUS_ICON: Record<ReconciledItem['status'], string> = {
  perfect: '✅',
  extra: '➕',
  missing: '➖',
  attention: '⚠️',
};

export default function ReceiptReconciliationPage() {
  const { t } = useTranslation(['shopping', 'common']);
  const location = useLocation();
  const navigate = useNavigate();
  const { showSnackbar } = useSnackbar();

  // The purchase record is passed via router state
  const record = (location.state as { record?: PurchaseRecord } | null)?.record ?? null;

  const {
    reconciledList,
    ocrTotal,
    checksumValid,
    handleOcrData,
    markAsAccepted
  } = useReceiptReconciliation(record);

  const [ocrLoading, setOcrLoading] = useState(false);

  if (!record) {
    return (
      <div className="page-narrow">
        <PageHeader title={t('reconcile.notFoundTitle')} gradient={false} />
        <div className="empty-state">
          <div className="empty-state-icon">🧾</div>
          <p>{t('reconcile.notFoundMsg')}</p>
          <Button className="mt-md" onClick={() => navigate('/shoppinglist')}>{t('reconcile.back')}</Button>
        </div>
      </div>
    );
  }

  async function handleOcrUpload(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (!file) return;

    setOcrLoading(true);
    try {
      const result = await shoppingApi.parseReceiptOcr(file);
      if (result.success && result.items?.length > 0) {
        handleOcrData(result.items, result.total || 0);
      } else {
        showSnackbar(t('nfce.extractError'), 'error');
      }
    } catch (err: unknown) {
      showSnackbar(t('nfce.ocrError') + (err instanceof Error ? err.message : String(err)), 'error');
    }
    setOcrLoading(false);
    e.target.value = '';
  }

  // A gravação da conciliação depende de um endpoint que ainda não existe no backend.
  // Antes esta tela mostrava "conciliada com sucesso" sem salvar nada — agora avisa.
  function confirmReconciliation() {
    showSnackbar(t('reconcile.notImplemented'), 'warning');
  }

  const hasData = reconciledList.length > 0;
  const purchaseDate = new Date(record.purchasedAt).toLocaleDateString();

  const describe = (item: ReconciledItem) => {
    switch (item.status) {
      case 'missing':
        return t('reconcile.expected', { qty: item.expectedQuantity, unit: item.unit, price: formatCurrency(item.expectedPrice || 0) });
      case 'extra':
        return t('reconcile.extra', { qty: item.ocrQuantity, unit: item.unit, price: formatCurrency(item.ocrPrice || 0) });
      case 'perfect':
        return t('reconcile.read', { qty: item.ocrQuantity, unit: item.unit, price: formatCurrency(item.ocrPrice || 0) });
      case 'attention':
        return (
          <>
            {t('reconcile.expected', { qty: item.expectedQuantity, unit: item.unit, price: formatCurrency(item.expectedPrice || 0) })}
            <br />
            {t('reconcile.read', { qty: item.ocrQuantity, unit: item.unit, price: formatCurrency(item.ocrPrice || 0) })}
          </>
        );
    }
  };

  return (
    <div className="page-narrow">
      <PageHeader
        title={t('reconcile.title')}
        actions={<Button variant="secondary" onClick={() => navigate(-1)}>{t('reconcile.back')}</Button>}
      />

      {!hasData && !ocrLoading && (
        <div className="glass-card p-lg stack stack--md text-center">
          <p className="text-secondary m-0">
            <Trans i18nKey="reconcile.intro" ns="shopping" values={{ date: purchaseDate }} components={{ strong: <strong /> }} />
          </p>
          <label className="btn btn-primary btn-lg file-button">
            {t('reconcile.uploadBtn')}
            <input type="file" accept="image/*" capture="environment" onChange={handleOcrUpload} />
          </label>
        </div>
      )}

      {ocrLoading && (
        <div className="glass-card p-lg loading-block">
          <div className="skeleton loading-block-spinner" />
          <span className="font-semibold text-accent">{t('reconcile.reading')}</span>
        </div>
      )}

      {hasData && (
        <>
          <div className="glass-card p-md mb-md row row--between row--wrap">
            <div className="text-sm text-secondary">
              <p className="m-0">{t('reconcile.expectedItems', { count: record.items.length })}</p>
              <p className="m-0">{t('reconcile.receiptItems', { count: reconciledList.filter(i => i.status !== 'missing').length })}</p>
            </div>
            <div className="text-right">
              <p className="m-0 text-xs text-secondary">{t('reconcile.receiptTotal')}</p>
              <p className="m-0 font-bold text-lg">{formatCurrency(ocrTotal)}</p>
              {!checksumValid && (
                <p className="m-0 text-xs text-danger">{t('reconcile.checksumWarning')}</p>
              )}
            </div>
          </div>

          <div className="stack mb-lg">
            {reconciledList.map(item => (
              <div key={item.id} className="list-row list-row--card">
                <div className="row grow">
                  <span className="text-xl shrink-0" aria-hidden="true">{STATUS_ICON[item.status]}</span>
                  <div className="list-row-main">
                    <p className="list-row-title text-capitalize">{item.name}</p>
                    <p className="list-row-meta">{describe(item)}</p>
                  </div>
                </div>
                {item.status === 'attention' && (
                  <Button variant="secondary" size="sm" onClick={() => markAsAccepted(item.id)}>
                    {t('reconcile.acceptBtn')}
                  </Button>
                )}
              </div>
            ))}
          </div>

          <ActionRow>
            <Button variant="secondary" onClick={() => navigate(-1)}>{t('reconcile.cancelBtn')}</Button>
            <Button variant="primary" onClick={confirmReconciliation}>{t('reconcile.confirmBtn')}</Button>
          </ActionRow>
        </>
      )}
    </div>
  );
}
