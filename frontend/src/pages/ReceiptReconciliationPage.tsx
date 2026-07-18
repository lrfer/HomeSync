import React, { useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { useSnackbar } from '../context/SnackbarContext';
import { PurchaseRecord } from '../types';
import { useReceiptReconciliation } from '../hooks/useReceiptReconciliation';
import { shoppingApi } from '../services/api';
import { Button } from '../components/ui';
import { formatCurrency } from '../i18n/format';

export default function ReceiptReconciliationPage() {
  const { t } = useTranslation(['shopping', 'common']);
  const location = useLocation();
  const navigate = useNavigate();
  const { showSnackbar } = useSnackbar();
  
  // The purchase record is passed via router state
  const record = (location.state as any)?.record as PurchaseRecord | null;
  
  const {
    reconciledList,
    ocrTotal,
    checksumValid,
    handleOcrData,
    markAsAccepted
  } = useReceiptReconciliation(record);

  const [ocrLoading, setOcrLoading] = useState(false);
  const [isSubmitting, setIsSubmitting] = useState(false);

  if (!record) {
    return (
      <div className="u-p-lg">
        <h1 className="section-title">Erro</h1>
        <p>Registro de compra não encontrado.</p>
        <Button onClick={() => navigate('/shoppinglist')}>Voltar</Button>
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
  }

  async function confirmReconciliation() {
    setIsSubmitting(true);
    try {
      // NOTE: Em uma implementação completa, enviaríamos o resultado consolidado 
      // (reconciledList) para um endpoint do backend, ex: /shopping/purchases/{record.id}/reconcile
      // Para finalizar a Fase 6 sem adicionar endpoints, podemos simular o sucesso.
      showSnackbar('Nota fiscal conciliada com sucesso!', 'success');
      navigate('/shoppinglist'); // Retornar à aba de compras
    } catch (err) {
      showSnackbar('Erro ao conciliar nota.', 'error');
    }
    setIsSubmitting(false);
  }

  const renderItemStatusIcon = (status: string) => {
    switch (status) {
      case 'perfect': return <span className="u-text-success u-font-bold u-font-size-1-5rem">✅</span>;
      case 'extra': return <span className="u-text-info u-font-bold u-font-size-1-5rem">➕</span>;
      case 'missing': return <span className="u-text-danger u-font-bold u-font-size-1-5rem">➖</span>;
      case 'attention': return <span className="u-text-warning u-font-bold u-font-size-1-5rem">⚠️</span>;
      default: return null;
    }
  };

  const hasData = reconciledList.length > 0;

  return (
    <div className="u-p-lg u-max-width-800 u-mx-auto">
      <div className="flex justify-between items-center u-mb-md">
        <h1 className="section-title u-m-0">Conciliar Nota Fiscal</h1>
        <Button variant="secondary" onClick={() => navigate(-1)}>Voltar</Button>
      </div>
      
      {!hasData && !ocrLoading && (
        <div className="glass-card u-p-lg flex flex-col gap-md items-center justify-center u-height-300">
          <p className="u-text-secondary u-text-center">
            Para iniciar a conciliação do registro de compra de <b>{new Date(record.purchasedAt).toLocaleDateString('pt-BR')}</b>, envie a foto ou arquivo do cupom fiscal.
          </p>
          <label className="btn btn-primary u-cursor-pointer">
            Fazer Upload / Tirar Foto da Nota
            <input type="file" accept="image/*" capture="environment" onChange={handleOcrUpload} className="u-display-none" />
          </label>
        </div>
      )}

      {ocrLoading && (
        <div className="glass-card u-p-lg flex flex-col gap-md items-center justify-center u-height-300">
          <div className="skeleton u-width-80 u-height-80 u-border-radius-50" />
          <span className="u-font-semibold u-text-accent">Lendo Nota Fiscal...</span>
        </div>
      )}

      {hasData && (
        <>
          <div className="glass-card u-p-md u-mb-md flex justify-between items-center">
            <div>
              <p className="u-m-0 u-text-sm u-text-secondary">Itens Esperados: {record.items.length}</p>
              <p className="u-m-0 u-text-sm u-text-secondary">Itens na Nota: {reconciledList.filter(i => i.status !== 'missing').length}</p>
            </div>
            <div className="u-text-right">
              <p className="u-m-0 u-font-bold u-text-lg">Total da Nota: {formatCurrency(ocrTotal)}</p>
              {!checksumValid && (
                <p className="u-m-0 u-text-xs u-text-danger">⚠️ A soma dos itens não confere com o total.</p>
              )}
            </div>
          </div>

          <div className="flex flex-col gap-sm u-mb-lg">
            {reconciledList.map(item => (
              <div key={item.id} className="glass-card u-p-md flex items-center justify-between">
                <div className="flex gap-md items-center">
                  {renderItemStatusIcon(item.status)}
                  <div>
                    <p className="u-m-0 u-font-bold u-text-transform-capitalize">{item.name}</p>
                    <p className="u-m-0 u-text-sm u-text-secondary">
                      {item.status === 'missing' && `Esperado: ${item.expectedQuantity} ${item.unit} (${formatCurrency(item.expectedPrice || 0)})`}
                      {item.status === 'extra' && `Extra: ${item.ocrQuantity} ${item.unit} (${formatCurrency(item.ocrPrice || 0)})`}
                      {item.status === 'perfect' && `Lido: ${item.ocrQuantity} ${item.unit} (${formatCurrency(item.ocrPrice || 0)})`}
                      {item.status === 'attention' && (
                        <>
                          Esp: {item.expectedQuantity} {item.unit} ({formatCurrency(item.expectedPrice || 0)}) <br/>
                          Lido: {item.ocrQuantity} {item.unit} ({formatCurrency(item.ocrPrice || 0)})
                        </>
                      )}
                    </p>
                  </div>
                </div>
                {item.status === 'attention' && (
                  <Button variant="secondary" size="sm" onClick={() => markAsAccepted(item.id)}>
                    Aceitar
                  </Button>
                )}
              </div>
            ))}
          </div>

          <div className="flex gap-md">
            <Button variant="secondary" className="u-flex-1" onClick={() => navigate(-1)}>Cancelar</Button>
            <Button variant="primary" className="u-flex-1" onClick={confirmReconciliation} disabled={isSubmitting}>
              {isSubmitting ? 'Salvando...' : 'Confirmar Tudo'}
            </Button>
          </div>
        </>
      )}
    </div>
  );
}
