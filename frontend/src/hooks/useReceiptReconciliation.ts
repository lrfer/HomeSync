import { useState, useMemo, useCallback } from 'react';
import { PurchaseRecord, PurchaseRecordItem, NfceOcrItem } from '../types';

export type ReconciledItemStatus = 'perfect' | 'extra' | 'missing' | 'attention';

export interface ReconciledItem {
  id: string; // virtual ID for list keys
  status: ReconciledItemStatus;
  name: string;
  expectedQuantity: number | null;
  expectedPrice: number | null;
  ocrQuantity: number | null;
  ocrPrice: number | null;
  unit: string;
  // If the user accepts an 'attention', we learn the synonym mapping
  learnedSynonym?: { from: string, to: string };
}

export function useReceiptReconciliation(record: PurchaseRecord | null) {
  const [ocrItems, setOcrItems] = useState<NfceOcrItem[]>([]);
  const [ocrTotal, setOcrTotal] = useState(0);
  
  // A mapping of user decisions to override automatic classification
  // e.g. "I accept this attention item as a match"
  const [manualAcceptances, setManualAcceptances] = useState<Set<string>>(new Set());

  const handleOcrData = useCallback((items: NfceOcrItem[], total: number) => {
    setOcrItems(items);
    setOcrTotal(total);
    setManualAcceptances(new Set());
  }, []);

  const reconciledList = useMemo(() => {
    if (!record) return [];

    const result: ReconciledItem[] = [];
    const recordItems = [...record.items];
    const receiptItems = [...ocrItems];

    // Simple matching algorithm
    // 1. Find perfect matches (name matches and quantity matches, or price was null)
    for (let i = recordItems.length - 1; i >= 0; i--) {
      const exp = recordItems[i];
      const matchIdx = receiptItems.findIndex(r => r.name.toLowerCase() === exp.name.toLowerCase());
      
      if (matchIdx !== -1) {
        const ocr = receiptItems[matchIdx];
        const isQtyMatch = Math.abs(ocr.quantity - exp.quantity) < 0.01;
        const isPriceMatch = exp.price == null || Math.abs(ocr.price - exp.price) < 0.05; // 5 cents tolerance
        
        const id = `match-${i}-${matchIdx}`;
        const isManuallyAccepted = manualAcceptances.has(id);

        if ((isQtyMatch && isPriceMatch) || isManuallyAccepted) {
          result.push({
            id,
            status: 'perfect',
            name: exp.name,
            expectedQuantity: exp.quantity,
            expectedPrice: exp.price,
            ocrQuantity: ocr.quantity,
            ocrPrice: ocr.price,
            unit: exp.unit
          });
        } else {
          result.push({
            id,
            status: 'attention',
            name: exp.name,
            expectedQuantity: exp.quantity,
            expectedPrice: exp.price,
            ocrQuantity: ocr.quantity,
            ocrPrice: ocr.price,
            unit: exp.unit
          });
        }
        
        // Remove from pools
        recordItems.splice(i, 1);
        receiptItems.splice(matchIdx, 1);
      }
    }

    // 2. Remaining record items are missing from receipt
    recordItems.forEach((exp, i) => {
      result.push({
        id: `missing-${i}`,
        status: 'missing',
        name: exp.name,
        expectedQuantity: exp.quantity,
        expectedPrice: exp.price,
        ocrQuantity: null,
        ocrPrice: null,
        unit: exp.unit
      });
    });

    // 3. Remaining receipt items are extras (impulse buys)
    receiptItems.forEach((ocr, i) => {
      result.push({
        id: `extra-${i}`,
        status: 'extra',
        name: ocr.name,
        expectedQuantity: null,
        expectedPrice: null,
        ocrQuantity: ocr.quantity,
        ocrPrice: ocr.price,
        unit: ocr.unit
      });
    });

    return result;
  }, [record, ocrItems, manualAcceptances]);

  const checksumValid = useMemo(() => {
    if (!ocrItems.length) return true;
    const sum = ocrItems.reduce((acc, curr) => acc + (curr.price * curr.quantity), 0);
    return Math.abs(sum - ocrTotal) < 0.1; // 10 cents tolerance due to rounding
  }, [ocrItems, ocrTotal]);

  const markAsAccepted = useCallback((id: string) => {
    setManualAcceptances(prev => {
      const next = new Set(prev);
      next.add(id);
      return next;
    });
  }, []);

  return {
    reconciledList,
    ocrTotal,
    checksumValid,
    handleOcrData,
    markAsAccepted
  };
}
