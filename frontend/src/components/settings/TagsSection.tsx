import { useState, useEffect, useCallback } from 'react';
import { tagsApi } from '../../services/api';
import { Tag } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { useTranslation } from 'react-i18next';
import { Button, Dialog } from '../ui';
import { getErrorMessage } from '../../utils/getErrorMessage';

interface TagsSectionProps {
  isOpen: boolean;
  onClose: () => void;
}

export function TagsSection({ isOpen, onClose }: TagsSectionProps) {
  const { showSnackbar } = useSnackbar();
  const { t } = useTranslation(['settings', 'common']);
  const [tags, setTags] = useState<Tag[]>([]);
  const [loading, setLoading] = useState(false);
  const [newName, setNewName] = useState('');
  const [editingId, setEditingId] = useState<string | null>(null);
  const [editName, setEditName] = useState('');

  const loadTags = useCallback(async () => {
    setLoading(true);
    try {
      const data = await tagsApi.getTree('shopping');
      setTags(data);
    } catch (err) {
      showSnackbar(t('tags.loadError', 'Erro ao carregar tags: ') + getErrorMessage(err), 'error');
    }
    setLoading(false);
  }, [showSnackbar, t]);

  useEffect(() => {
    if (isOpen) {
      loadTags();
    }
  }, [isOpen, loadTags]);

  const handleCreate = async () => {
    if (!newName.trim()) return;
    try {
      await tagsApi.create(newName.trim());
      setNewName('');
      loadTags();
    } catch (err) {
      showSnackbar(t('tags.createError', 'Erro ao criar tag: ') + getErrorMessage(err), 'error');
    }
  };

  const handleDelete = async (id: string) => {
    try {
      await tagsApi.delete(id);
      loadTags();
    } catch (err) {
      showSnackbar(t('tags.deleteError', 'Erro ao apagar tag: ') + getErrorMessage(err), 'error');
    }
  };

  const handleRename = async (id: string) => {
    if (!editName.trim()) return;
    try {
      await tagsApi.rename(id, editName.trim());
      setEditingId(null);
      loadTags();
    } catch (err) {
      showSnackbar(t('tags.renameError', 'Erro ao renomear tag: ') + getErrorMessage(err), 'error');
    }
  };

  const renderEditor = (id: string) => (
    <div className="input-group">
      <input
        type="text"
        className="input-group-grow control-sm"
        value={editName}
        onChange={e => setEditName(e.target.value)}
        onKeyDown={e => e.key === 'Enter' && handleRename(id)}
        autoFocus
      />
      <Button variant="primary" size="sm" className="btn-icon" onClick={() => handleRename(id)} aria-label={t('common:action.save')}>💾</Button>
      <Button variant="secondary" size="sm" className="btn-icon" onClick={() => setEditingId(null)} aria-label={t('common:action.cancel')}>✕</Button>
    </div>
  );

  const renderActions = (tag: Tag) => (
    <div className="list-row-actions">
      <span className="text-xs text-secondary">{t('tags.itemCount', { count: tag.itemCount, defaultValue: '{{count}} itens' })}</span>
      <Button variant="secondary" size="sm" className="btn-icon" onClick={() => { setEditingId(tag.id); setEditName(tag.name); }} aria-label={t('common:action.edit')}>✏️</Button>
      <Button variant="danger" size="sm" className="btn-icon" onClick={() => handleDelete(tag.id)} aria-label={t('common:action.delete')}>✕</Button>
    </div>
  );

  return (
    <Dialog open={isOpen} onClose={onClose} title={`🏷️ ${t('tags.title', 'Categorias e Listas')}`} variant="drawer" closeLabel={t('common:action.close')}>
      <div className="stack stack--md">
        <p className="text-secondary text-sm m-0">
          {t('tags.desc', 'Gerencie as listas (principais) e categorias (subtags) para organizar suas compras. O sistema suporta até 2 níveis (ex: "Mercado / Laticínios").')}
        </p>

        <div className="input-group">
          <input
            type="text"
            className="input-group-grow"
            placeholder={t('tags.createPlaceholder', 'Nova lista ou lista/subtag...')}
            value={newName}
            onChange={e => setNewName(e.target.value)}
            onKeyDown={e => e.key === 'Enter' && handleCreate()}
          />
          <Button variant="primary" onClick={handleCreate}>{t('common:action.add')}</Button>
        </div>

        {loading ? (
          <div className="skeleton w-full u-height-200" />
        ) : (
          <div className="stack">
            {tags.map(tag => (
              <div key={tag.id} className="member-card">
                {editingId === tag.id ? renderEditor(tag.id) : (
                  <div className="list-row" style={{ padding: 0, border: 'none' }}>
                    <strong className="text-base text-truncate grow">{tag.name}</strong>
                    {tag.name !== 'Geral' ? renderActions(tag) : (
                      <span className="text-xs text-secondary">{t('tags.itemCount', { count: tag.itemCount, defaultValue: '{{count}} itens' })}</span>
                    )}
                  </div>
                )}

                {tag.children?.length > 0 && (
                  <div className="stack stack--xs mt-sm" style={{ marginLeft: 12, paddingLeft: 8, borderLeft: '2px solid var(--border-color)' }}>
                    {tag.children.map(sub => (
                      <div key={sub.id}>
                        {editingId === sub.id ? renderEditor(sub.id) : (
                          <div className="list-row" style={{ padding: '4px 0', border: 'none' }}>
                            <span className="text-sm text-secondary text-truncate grow">• {sub.name}</span>
                            {renderActions(sub)}
                          </div>
                        )}
                      </div>
                    ))}
                  </div>
                )}
              </div>
            ))}
          </div>
        )}
      </div>
    </Dialog>
  );
}
