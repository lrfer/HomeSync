import { useState } from 'react';
import { useTranslation } from 'react-i18next';

interface PreferencesSectionProps {
  isOpen: boolean;
  onClose: () => void;
}

export function PreferencesSection({ isOpen, onClose }: PreferencesSectionProps) {
  const { t, i18n } = useTranslation(['settings']);
  const [measureSystem, setMeasureSystem] = useState(() => localStorage.getItem('measureSystem') || 'metric');
  const [numberFormat, setNumberFormat] = useState(() => localStorage.getItem('numberFormat') || 'comma');

  if (!isOpen) return null;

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
    <div className="drawer-overlay" onClick={onClose}>
      <div className="drawer-content" onClick={(e) => e.stopPropagation()}>
        <div className="drawer-header">
          <h3>{t('preferences.title')}</h3>
          <button className="drawer-close" onClick={onClose}>✕</button>
        </div>
        
        <div className="flex flex-col gap-sm u-mt-sm">
          <div>
            <label className="form-label u-text-sm">{t('preferences.language')}</label>
            <select 
              value={i18n.language} 
              onChange={(e) => handleLanguageChange(e.target.value)}
              className="u-w-full u-text-primary u-padding-10px u-background-bg-secondary u-border-1px-solid-rgba-255-255-255-0-08 u-border-radius-border-radius-sm u-outline-none"
            >
              <option value="pt-BR">Português (Brasil)</option>
              <option value="en">English</option>
            </select>
          </div>
          <div>
            <label className="form-label u-text-sm">{t('preferences.measureSystem')}</label>
            <select 
              value={measureSystem} 
              onChange={(e) => handleMeasureSystemChange(e.target.value)}
              className="u-w-full u-text-primary u-padding-10px u-background-bg-secondary u-border-1px-solid-rgba-255-255-255-0-08 u-border-radius-border-radius-sm u-outline-none"
            >
              <option value="metric">{t('preferences.measureMetric')}</option>
              <option value="imperial">{t('preferences.measureImperial')}</option>
            </select>
          </div>
          <div>
            <label className="form-label u-text-sm">{t('preferences.numberFormat')}</label>
            <select 
              value={numberFormat} 
              onChange={(e) => handleNumberFormatChange(e.target.value)}
              className="u-w-full u-text-primary u-padding-10px u-background-bg-secondary u-border-1px-solid-rgba-255-255-255-0-08 u-border-radius-border-radius-sm u-outline-none"
            >
              <option value="comma">{t('preferences.numberComma')}</option>
              <option value="dot">{t('preferences.numberDot')}</option>
            </select>
          </div>
        </div>
      </div>
    </div>
  );
}
