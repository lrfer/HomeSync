import { renderHook, act, waitFor } from '@testing-library/react';
import { useShoppingOverlay } from '../useShoppingOverlay';
import { ShoppingItem } from '../../types';

function item(id: string, name: string, isChecked = false): ShoppingItem {
  return { id, name, quantity: 1, unit: 'un', isChecked, tags: [], listName: 'Geral', tagId: 'tag-1' };
}

function setup(items: ShoppingItem[], onToggleCheck = jest.fn(() => Promise.resolve())) {
  const onFinish = jest.fn();
  const onExit = jest.fn();
  const hook = renderHook(
    ({ list }: { list: ShoppingItem[] }) => useShoppingOverlay({
      items: list,
      onToggleCheck,
      onFinishShoppingFromMode: onFinish,
      onExitMode: onExit,
    }),
    { initialProps: { list: items } },
  );
  return { hook, onToggleCheck, onFinish, onExit };
}

describe('useShoppingOverlay', () => {
  it('marcar persiste imediatamente (D6)', async () => {
    const leite = item('i1', 'Leite');
    const { hook, onToggleCheck } = setup([leite]);

    await act(async () => { await hook.result.current.handleShoppingTap(leite); });

    expect(onToggleCheck).toHaveBeenCalledWith(leite, true);
  });

  it('um toque só NÃO desmarca — exige duplo-toque', async () => {
    const leite = item('i1', 'Leite', true);
    const { hook, onToggleCheck } = setup([leite]);

    await act(async () => { await hook.result.current.handleShoppingTap(leite); });
    expect(onToggleCheck).not.toHaveBeenCalled();

    await act(async () => { await hook.result.current.handleShoppingTap(leite); });
    expect(onToggleCheck).toHaveBeenCalledWith(leite, false);
  });

  it('item que some do servidor vira FANTASMA: continua visível e riscado (D8)', async () => {
    const leite = item('i1', 'Leite', true);
    const pao = item('i2', 'Pão');
    const { hook } = setup([leite, pao]);

    await waitFor(() => expect(hook.result.current.rows).toHaveLength(2));

    // Outro comprador finalizou "Leite": ele sai da resposta do servidor.
    act(() => { hook.rerender({ list: [pao] }); });

    const rows = hook.result.current.rows;
    expect(rows).toHaveLength(2);
    const ghost = rows.find(r => r.item.id === 'i1');
    expect(ghost?.isGhost).toBe(true);
    expect(hook.result.current.ghostCount).toBe(1);
  });

  it('o fantasma NÃO entra no payload de finalização (evita entrar 2× na dispensa)', async () => {
    const leite = item('i1', 'Leite', true);
    const pao = item('i2', 'Pão', true);
    const { hook, onFinish } = setup([leite, pao]);

    await waitFor(() => expect(hook.result.current.rows).toHaveLength(2));
    act(() => { hook.rerender({ list: [pao] }); });

    act(() => { hook.result.current.finish(); });

    const [checkedIds] = onFinish.mock.calls[0];
    expect(Array.from(checkedIds)).toEqual(['i2']);
  });

  // O fantasma nasce DESMARCADO no retrato: B abriu a sessão antes de A marcar e finalizar. Um
  // toque aqui passaria pelo caminho "marcar" e mandaria um PUT de item que não existe mais.
  it('tocar num fantasma não persiste nada', async () => {
    const leite = item('i1', 'Leite', false);
    const pao = item('i2', 'Pão');
    const { hook, onToggleCheck } = setup([leite, pao]);

    await waitFor(() => expect(hook.result.current.rows).toHaveLength(2));
    act(() => { hook.rerender({ list: [pao] }); });

    const ghost = hook.result.current.rows.find(r => r.isGhost)!;
    await act(async () => { await hook.result.current.handleShoppingTap(ghost.item); });

    // O item já não existe no servidor — um toque aqui só poderia gerar um 404.
    expect(onToggleCheck).not.toHaveBeenCalled();
  });

  it('conta os não marcados para o modal de finalização (D7)', async () => {
    const { hook } = setup([item('i1', 'Leite', true), item('i2', 'Pão'), item('i3', 'Ovo')]);

    expect(hook.result.current.uncheckedCount).toBe(2);
  });
});
