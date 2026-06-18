import { showMessage } from '../showMessage';

describe('showMessage', () => {
  const showSnackbar = jest.fn();

  it('chama error para mensagem com "erro"', () => {
    showMessage(showSnackbar, 'Ocorreu um erro ao salvar');
    expect(showSnackbar).toHaveBeenCalledWith('Ocorreu um erro ao salvar', 'error');
  });

  it('chama error para mensagem com "falha"', () => {
    showMessage(showSnackbar, 'Falha ao conectar ao servidor');
    expect(showSnackbar).toHaveBeenCalledWith('Falha ao conectar ao servidor', 'error');
  });

  it('chama error para mensagem com "não foi"', () => {
    showMessage(showSnackbar, 'A operação não foi concluída');
    expect(showSnackbar).toHaveBeenCalledWith('A operação não foi concluída', 'error');
  });

  it('chama error para mensagem com "inválid"', () => {
    showMessage(showSnackbar, 'Formato inválido');
    expect(showSnackbar).toHaveBeenCalledWith('Formato inválido', 'error');
  });

  it('chama error para mensagem com "incorret"', () => {
    showMessage(showSnackbar, 'Senha incorreta');
    expect(showSnackbar).toHaveBeenCalledWith('Senha incorreta', 'error');
  });

  it('chama success para mensagem com "sucesso"', () => {
    showMessage(showSnackbar, 'Operação realizada com sucesso');
    expect(showSnackbar).toHaveBeenCalledWith('Operação realizada com sucesso', 'success');
  });

  it('chama success para mensagem com "salv"', () => {
    showMessage(showSnackbar, 'Item salvo com sucesso');
    expect(showSnackbar).toHaveBeenCalledWith('Item salvo com sucesso', 'success');
  });

  it('chama success para mensagem com "adicionad"', () => {
    showMessage(showSnackbar, 'Produto adicionado à dispensa');
    expect(showSnackbar).toHaveBeenCalledWith('Produto adicionado à dispensa', 'success');
  });

  it('chama success para mensagem com "excluid"', () => {
    showMessage(showSnackbar, 'Item excluido');
    expect(showSnackbar).toHaveBeenCalledWith('Item excluido', 'success');
  });

  it('chama success para mensagem com "atualizad"', () => {
    showMessage(showSnackbar, 'Perfil atualizado');
    expect(showSnackbar).toHaveBeenCalledWith('Perfil atualizado', 'success');
  });

  it('chama info para mensagem neutra', () => {
    showMessage(showSnackbar, 'Sincronizando dados');
    expect(showSnackbar).toHaveBeenCalledWith('Sincronizando dados', 'info');
  });

  it('chama info para string vazia', () => {
    showMessage(showSnackbar, '');
    expect(showSnackbar).toHaveBeenCalledWith('', 'info');
  });

  it('detecção é case-insensitive', () => {
    showMessage(showSnackbar, 'ERRO GRAVE');
    expect(showSnackbar).toHaveBeenCalledWith('ERRO GRAVE', 'error');
  });
});
