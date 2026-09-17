import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Dialog, FormField } from '../ui';

interface PreferencesSectionProps {
  isOpen: boolean;
  onClose: () => void;
}

export function PreferencesSection({ isOpen, onClose }: PreferencesSectionProps) {
  const { t, i18n } = useTranslation(['settings', 'common']);
  const [measureSystem, setMeasureSystem] = useState(() => localStorage.getItem('measureSystem') || 'metric');
  const [numberFormat, setNumberFormat] = useState(() => localStorage.getItem('numberFormat') || 'comma');

  function handleLanguageChange(lang: string) {
    i18n.changeLanguage(lang);
    localStorage.setItem('preferredLanguage', lang);
  }

  function handleMeasureSystemChange(val: string) {
    setMeasureSystem(val);
    localStorage.setItem('measureSystem', val);
    // Dispatch a storage event so other tabs/components can update if they listen to it
    window.dispatchEvent(new Event('storage'));
  }

  function handleNumberFormatChange(val: string) {
    setNumberFormat(val);
    localStorage.setItem('numberFormat', val);
    window.dispatchEvent(new Event('storage'));
  }

  return (
    <Dialog open={isOpen} onClose={onClose} title={t('preferences.title')} variant="drawer" closeLabel={t('common:action.close')}>
      <div className="stack">
        <FormField label={t('preferences.language')}>
          <select value={i18n.language} onChange={(e) => handleLanguageChange(e.target.value)}>
            <option value="pt-BR">Português (Brasil)</option>
            <option value="en">English</option>
          </select>
        </FormField>
        <FormField label={t('preferences.measureSystem')}>
          <select value={measureSystem} onChange={(e) => handleMeasureSystemChange(e.target.value)}>
            <option value="metric">{t('preferences.measureMetric')}</option>
            <option value="imperial">{t('preferences.measureImperial')}</option>
          </select>
        </FormField>
        <FormField label={t('preferences.numberFormat')}>
          <select value={numberFormat} onChange={(e) => handleNumberFormatChange(e.target.value)}>
            <option value="comma">{t('preferences.numberComma')}</option>
            <option value="dot">{t('preferences.numberDot')}</option>
          </select>
        </FormField>
      </div>
    </Dialog>
  );
}
