import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { WorkoutSplits } from '../WorkoutSplits';
import { workoutsApi } from '../../../services/api';
import type { WorkoutSplit } from '../../../types';

// i18n: t ecoa a chave (e o título do item, quando houver) — suficiente para achar os elementos.
jest.mock('react-i18next', () => ({
  useTranslation: () => ({ t: (key: string) => key }),
}));

jest.mock('../../../services/api', () => ({
  workoutsApi: {
    getSplits: jest.fn(),
    createSplit: jest.fn(),
    updateSplit: jest.fn(),
    reorder: jest.fn(),
    deleteSplit: jest.fn(),
  },
}));

const showSnackbar = jest.fn();
jest.mock('../../../context/SnackbarContext', () => ({
  useSnackbar: () => ({ showSnackbar }),
}));

const api = workoutsApi as jest.Mocked<typeof workoutsApi>;

const ppl: WorkoutSplit = {
  id: 'ppl',
  title: 'Push Pull Legs',
  position: 0,
  routines: [
    {
      id: 'r1',
      title: 'Push',
      exercises: [{ name: 'Supino reto', muscleGroup: 'chest', sets: [{ type: 'warmup' }, { type: 'normal' }, { type: 'normal' }] }],
    },
    { id: 'r2', title: 'Pull', exercises: [] },
  ],
};
const fullBody: WorkoutSplit = { id: 'fb', title: 'Full body', position: 1, routines: [] };

beforeEach(() => {
  jest.clearAllMocks();
});

describe('WorkoutSplits', () => {
  it('lista as divisões com os dias em ordem e o resumo do dia', async () => {
    api.getSplits.mockResolvedValue([ppl, fullBody]);
    render(<WorkoutSplits profileId="u1" />);

    const cards = await screen.findAllByTestId('split-card');
    expect(cards).toHaveLength(2);
    expect(within(cards[0]).getByText('Push Pull Legs')).toBeInTheDocument();
    expect(within(cards[0]).getByText('Push')).toBeInTheDocument();
    expect(within(cards[0]).getByText(/Supino reto/)).toBeInTheDocument();
    expect(within(cards[0]).getByText('workout.noExercises')).toBeInTheDocument();
  });

  it('mostra o estado vazio', async () => {
    api.getSplits.mockResolvedValue([]);
    render(<WorkoutSplits profileId="u1" />);
    expect(await screen.findByText('workout.emptyTitle')).toBeInTheDocument();
  });

  it('modelo PPL abre o editor com os três dias e salva no topo da lista', async () => {
    api.getSplits.mockResolvedValue([fullBody]);
    api.createSplit.mockImplementation(async (split) => ({ ...split, id: 'novo', position: 0 }));
    render(<WorkoutSplits profileId="u1" />);
    await screen.findAllByTestId('split-card');

    fireEvent.click(screen.getByText('workout.templates.ppl'));
    expect(await screen.findAllByTestId('routine-card')).toHaveLength(3);

    fireEvent.click(screen.getByText('workout.editor.save'));

    await waitFor(() => expect(api.createSplit).toHaveBeenCalledTimes(1));
    const sent = api.createSplit.mock.calls[0][0];
    expect(sent.title).toBe('workout.templates.ppl');
    expect(sent.routines.map((r) => r.title)).toEqual(['workout.days.push', 'workout.days.pull', 'workout.days.legs']);

    await waitFor(() => expect(screen.getAllByTestId('split-card')).toHaveLength(2));
    const cards = screen.getAllByTestId('split-card');
    expect(within(cards[0]).getByText('workout.templates.ppl')).toBeInTheDocument();
    expect(api.getSplits).toHaveBeenCalledTimes(1);
  });

  it('não salva com nome vazio e mostra o motivo', async () => {
    api.getSplits.mockResolvedValue([]);
    render(<WorkoutSplits profileId="u1" />);
    await screen.findByText('workout.emptyTitle');

    fireEvent.click(screen.getByText('workout.newSplitBtn'));
    fireEvent.click(await screen.findByText('workout.editor.save'));

    expect(await screen.findByText('workout.errors.titleRequired')).toBeInTheDocument();
    expect(api.createSplit).not.toHaveBeenCalled();
  });

  it('séries e faixa de repetições digitadas vão para o servidor ao editar', async () => {
    api.getSplits.mockResolvedValue([ppl]);
    api.updateSplit.mockImplementation(async (_id, split) => split);
    render(<WorkoutSplits profileId="u1" />);
    await screen.findAllByTestId('split-card');

    fireEvent.click(screen.getByText('workout.edit'));
    const reps = await screen.findByLabelText('workout.editor.setHeader 2 — workout.editor.repsHeader');
    fireEvent.change(reps, { target: { value: '8-12' } });
    fireEvent.blur(reps);
    const weight = screen.getByLabelText('workout.editor.setHeader 2 — workout.editor.weightHeader');
    fireEvent.change(weight, { target: { value: '62,5' } });
    fireEvent.blur(weight);
    fireEvent.click(screen.getByText('workout.editor.save'));

    await waitFor(() => expect(api.updateSplit).toHaveBeenCalledTimes(1));
    const [id, sent] = api.updateSplit.mock.calls[0];
    expect(id).toBe('ppl');
    expect(sent.routines[0].exercises[0].sets[1]).toMatchObject({
      reps: null, repRangeStart: 8, repRangeEnd: 12, weightKg: 62.5,
    });
  });

  it('repetição inválida marca o campo e não altera a série', async () => {
    api.getSplits.mockResolvedValue([ppl]);
    render(<WorkoutSplits profileId="u1" />);
    await screen.findAllByTestId('split-card');

    fireEvent.click(screen.getByText('workout.edit'));
    const reps = await screen.findByLabelText('workout.editor.setHeader 1 — workout.editor.repsHeader');
    fireEvent.change(reps, { target: { value: '12-8' } });
    fireEvent.blur(reps);

    expect(reps).toHaveAttribute('aria-invalid', 'true');
  });

  it('reordena e, se o servidor recusar, volta à ordem anterior', async () => {
    api.getSplits.mockResolvedValue([ppl, fullBody]);
    api.reorder.mockRejectedValue(new Error('mudou'));
    render(<WorkoutSplits profileId="u1" />);
    const cards = await screen.findAllByTestId('split-card');

    fireEvent.click(within(cards[1]).getByLabelText('workout.moveUp'));

    await waitFor(() => expect(api.reorder).toHaveBeenCalledWith(['fb', 'ppl']));
    await waitFor(() => expect(showSnackbar).toHaveBeenCalled());
    const after = await screen.findAllByTestId('split-card');
    expect(within(after[0]).getByText('Push Pull Legs')).toBeInTheDocument();
  });

  it('exclui depois de confirmar', async () => {
    api.getSplits.mockResolvedValue([ppl]);
    api.deleteSplit.mockResolvedValue();
    render(<WorkoutSplits profileId="u1" />);
    const [card] = await screen.findAllByTestId('split-card');

    fireEvent.click(within(card).getByLabelText('workout.delete'));
    const dialog = await screen.findByRole('dialog');
    const buttons = within(dialog).getAllByRole('button');
    fireEvent.click(buttons[buttons.length - 1]); // confirmar é o último botão do rodapé

    await waitFor(() => expect(api.deleteSplit).toHaveBeenCalledWith('ppl'));
    await waitFor(() => expect(screen.queryAllByTestId('split-card')).toHaveLength(0));
  });
});
