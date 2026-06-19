import i18n from 'i18next';
import { initReactI18next } from 'react-i18next';
import LanguageDetector from 'i18next-browser-languagedetector';
import { Device } from '@capacitor/device';
import { Preferences } from '@capacitor/preferences';

// Namespaces (serão preenchidos à medida que criamos os módulos)
import commonPT from './locales/pt-BR/common.json';
import commonEN from './locales/en/common.json';
import shoppingPT from './locales/pt-BR/shopping.json';
import shoppingEN from './locales/en/shopping.json';
import pantryPT from './locales/pt-BR/pantry.json';
import pantryEN from './locales/en/pantry.json';
import dietPT from './locales/pt-BR/diet.json';
import dietEN from './locales/en/diet.json';
import recipesPT from './locales/pt-BR/recipes.json';
import recipesEN from './locales/en/recipes.json';
import settingsPT from './locales/pt-BR/settings.json';
import settingsEN from './locales/en/settings.json';
import dashboardPT from './locales/pt-BR/dashboard.json';
import dashboardEN from './locales/en/dashboard.json';
import authPT from './locales/pt-BR/auth.json';
import authEN from './locales/en/auth.json';

const resources = {
  'pt-BR': {
    common: commonPT,
    shopping: shoppingPT,
    pantry: pantryPT,
    diet: dietPT,
    recipes: recipesPT,
    settings: settingsPT,
    dashboard: dashboardPT,
    auth: authPT,
  },
  'en': {
    common: commonEN,
    shopping: shoppingEN,
    pantry: pantryEN,
    diet: dietEN,
    recipes: recipesEN,
    settings: settingsEN,
    dashboard: dashboardEN,
    auth: authEN,
  },
};

const initI18n = async () => {
  let initialLng = 'pt-BR';

  try {
    const { value } = await Preferences.get({ key: 'lang' });
    if (value) {
      initialLng = value;
    } else {
      const { value: languageCode } = await Device.getLanguageCode();
      if (languageCode && languageCode.startsWith('en')) {
        initialLng = 'en';
      }
    }
  } catch (err) {
    console.warn('Could not determine language preference or device language', err);
  }

  await i18n
    .use(LanguageDetector)
    .use(initReactI18next)
    .init({
      resources,
      lng: initialLng,
      fallbackLng: 'pt-BR',
      ns: ['common'],
      defaultNS: 'common',
      interpolation: {
        escapeValue: false, // React já faz escape contra XSS
      },
    });
};

initI18n();

export default i18n;
