import { useTranslation } from 'react-i18next';

interface PreferencesSectionProps {
  isOpen: boolean;
  onClose: () => void;
}

export function PreferencesSection({ isOpen, onClose }: PreferencesSectionProps) {
  const { t, i18n } = useTranslation(['settings']);

  if (!isOpen) return null;

  function handleLanguageChange(lang: string) {
    i18n.changeLanguage(lang);
    localStorage.setItem('preferredLanguage', lang);
  }

  return (
    <div className="drawer-overlay" onClick={onClose}>
      <div className="drawer-content" onClick={(e) => e.stopPropagation()}>
        <div className="drawer-header">
          <h3>{t('preferences.title')}</h3>
          <button className="drawer-close" onClick={onClose}>✕</button>
        </div>
        
        <div className="flex flex-col gap-sm" style={{ marginTop: 'var(--space-sm)' }}>
          <div>
            <label className="form-label" style={{ fontSize: '0.85rem' }}>{t('preferences.language')}</label>
            <select 
              value={i18n.language} 
              onChange={(e) => handleLanguageChange(e.target.value)}
              style={{ width: '100%', padding: '10px', background: 'var(--bg-secondary)', border: '1px solid rgba(255,255,255,0.08)', borderRadius: 'var(--border-radius-sm)', color: 'var(--text-primary)', outline: 'none' }}
            >
              <option value="pt-BR">Português (Brasil)</option>
              <option value="en">English</option>
            </select>
          </div>
        </div>
      </div>
    </div>
  );
}
