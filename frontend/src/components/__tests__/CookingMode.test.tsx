import { render, screen, fireEvent, waitFor } from '@testing-library/react';
import CookingMode from '../CookingMode';

// i18n: t ecoa a chave (suficiente para smoke/comportamento).
jest.mock('react-i18next', () => ({
  useTranslation: () => ({ t: (key: string) => key }),
}));

// Roteamento: id fixo + navigate espionável.
const mockNavigate = jest.fn();
jest.mock('react-router-dom', () => ({
  useParams: () => ({ id: 'r1' }),
  useNavigate: () => mockNavigate,
}));

// API e contexto.
const getById = jest.fn();
const cook = jest.fn();
jest.mock('../../services/api', () => ({
  recipesApi: { getById: (id: string) => getById(id), cook: (id: string, portions: number) => cook(id, portions) },
}));
jest.mock('../../context/SnackbarContext', () => ({
  useSnackbar: () => ({ showSnackbar: jest.fn() }),
}));

// Hooks pesados (timer/wake-lock/swipe/voz) → stubs neutros.
jest.mock('../../hooks/useRecipeTimer', () => ({
  useRecipeTimer: () => ({
    timerSeconds: 0, timerActive: false, initialTimerSeconds: 0,
    toggleTimer: jest.fn(), resetTimer: jest.fn(), addTime: jest.fn(),
  }),
}));
jest.mock('../../hooks/useWakeLock', () => ({
  useWakeLock: () => ({ isScreenActive: false, toggleWakeLock: jest.fn(), requestWakeLock: jest.fn() }),
}));
jest.mock('../../hooks/useSwipeGesture', () => ({
  useSwipeGesture: () => ({ handleTouchStart: jest.fn(), handleTouchEnd: jest.fn() }),
}));
jest.mock('../../hooks/useSpeechCommands', () => ({
  useSpeechCommands: () => ({ voiceCommandsActive: false, toggleVoiceCommands: jest.fn() }),
}));

// Carrossel expõe o passo atual para asserção de navegação; controles do timer são irrelevantes.
jest.mock('../recipes/CookingModeCarousel', () => ({
  CookingModeCarousel: (props: { currentStepIndex: number; currentStepText: string }) => {
    const React = require('react');
    return React.createElement(
      'div',
      { 'data-testid': 'carousel', 'data-step': props.currentStepIndex },
      props.currentStepText,
    );
  },
}));
jest.mock('../recipes/CookingTimerControls', () => ({
  CookingTimerControls: () => null,
}));

const multiStepRecipe = {
  id: 'r1', title: 'Bolo de Cenoura', description: '', tags: [], ingredients: [],
  steps: ['Rale a cenoura', 'Misture os ovos', 'Asse por 40 min'], servings: 4,
};

describe('CookingMode', () => {
  beforeEach(() => jest.clearAllMocks());

  it('mostra loading e depois renderiza título e primeiro passo', async () => {
    getById.mockResolvedValueOnce(multiStepRecipe);
    render(<CookingMode />);

    expect(screen.getByText('cooking.loading')).toBeInTheDocument();

    expect(await screen.findByText(/Bolo de Cenoura/)).toBeInTheDocument();
    expect(screen.getByTestId('carousel')).toHaveTextContent('Rale a cenoura');
    expect(getById).toHaveBeenCalledWith('r1');
  });

  it('avança e retrocede o passo com os botões de navegação', async () => {
    getById.mockResolvedValueOnce(multiStepRecipe);
    render(<CookingMode />);
    await screen.findByText(/Bolo de Cenoura/);

    fireEvent.click(screen.getByText('cooking.nextBtn'));
    expect(screen.getByTestId('carousel')).toHaveTextContent('Misture os ovos');

    fireEvent.click(screen.getByText('cooking.prevBtn'));
    expect(screen.getByTestId('carousel')).toHaveTextContent('Rale a cenoura');
  });

  it('no último passo, finalizar chama recipesApi.cook e navega', async () => {
    getById.mockResolvedValueOnce({ ...multiStepRecipe, steps: ['Passo único'] });
    cook.mockResolvedValueOnce(undefined);
    render(<CookingMode />);
    await screen.findByText(/Bolo de Cenoura/);

    fireEvent.click(screen.getByText('cooking.finishBtn'));

    await waitFor(() => expect(cook).toHaveBeenCalledWith('r1', 4));
    expect(mockNavigate).toHaveBeenCalledWith('/recipe/r1');
  });
});
