type ShowSnackbar = (message: string, type?: 'success' | 'error' | 'warning' | 'info') => void;

const ERROR_KEYWORDS = ['erro', 'falha', 'não foi', 'inválid', 'obrigató', 'incorret', 'não suport'];
const SUCCESS_KEYWORDS = [
  'sucesso', 'salv', 'adicionad', 'importad', 'excluid', 'deletad',
  'gerado', 'atualizad', 'removid', 'copiado', 'cozinhad', 'registrad', 'confirmad'
];

export function showMessage(showSnackbar: ShowSnackbar, msg: string): void {
  const lower = msg.toLowerCase();
  if (ERROR_KEYWORDS.some(k => lower.includes(k))) {
    showSnackbar(msg, 'error');
  } else if (SUCCESS_KEYWORDS.some(k => lower.includes(k))) {
    showSnackbar(msg, 'success');
  } else {
    showSnackbar(msg, 'info');
  }
}
