import { useState, useEffect } from 'react';
import { tagsApi } from '../../services/api';
import { Tag } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { useTranslation } from 'react-i18next';
import { Button } from '../ui';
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

  const loadTags = async () => {
    setLoading(true);
    try {
      const data = await tagsApi.getTree('shopping');
      setTags(data);
    } catch (err) {
      showSnackbar(t('tags.loadError', 'Erro ao carregar tags: ') + getErrorMessage(err), 'error');
    }
    setLoading(false);
  };

  useEffect(() => {
    if (isOpen) {
      loadTags();
    }
  }, [isOpen]);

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

  if (!isOpen) return null;

  return (
    <div className="drawer open">
      <div className="drawer-overlay" onClick={onClose} />
      <div className="drawer-content">
        <div className="drawer-header">
          <h2>🏷️ {t('tags.title', 'Categorias e Listas')}</h2>
          <button className="close-btn" onClick={onClose}>✕</button>
        </div>
        
        <div className="u-p-md flex flex-col gap-md">
          <p className="u-text-secondary u-text-sm">
            {t('tags.desc', 'Gerencie as listas (principais) e categorias (subtags) para organizar suas compras. O sistema suporta até 2 níveis (ex: "Mercado / Laticínios").')}
          </p>

          <div className="flex gap-sm">
            <input 
              type="text" 
              className="form-input u-flex-1" 
              placeholder={t('tags.createPlaceholder', 'Nova lista ou lista/subtag...')} 
              value={newName} 
              onChange={e => setNewName(e.target.value)}
              onKeyDown={e => e.key === 'Enter' && handleCreate()}
            />
            <Button variant="primary" onClick={handleCreate}>{t('common:action.add')}</Button>
          </div>

          {loading ? (
            <div className="skeleton u-w-full u-height-200" />
          ) : (
            <div className="flex flex-col gap-sm">
              {tags.map(tag => (
                <div key={tag.id} className="glass-card u-p-sm">
                  {editingId === tag.id ? (
                    <div className="flex gap-sm items-center">
                      <input 
                        type="text" 
                        className="form-input u-flex-1" 
                        value={editName} 
                        onChange={e => setEditName(e.target.value)}
                        onKeyDown={e => e.key === 'Enter' && handleRename(tag.id)}
                      />
                      <Button variant="primary" size="sm" onClick={() => handleRename(tag.id)}>💾</Button>
                      <Button variant="secondary" size="sm" onClick={() => setEditingId(null)}>✕</Button>
                    </div>
                  ) : (
                    <div className="flex flex-col">
                      <div className="flex justify-between items-center">
                        <strong className="u-text-base">{tag.name}</strong>
                        <div className="flex gap-sm items-center">
                          <span className="u-text-xs u-text-secondary">{tag.itemCount} itens ativos</span>
                          {tag.name !== 'Geral' && (
                            <>
                              <Button variant="secondary" size="sm" onClick={() => { setEditingId(tag.id); setEditName(tag.name); }}>✏️</Button>
                              <Button variant="danger" size="sm" onClick={() => handleDelete(tag.id)}>✕</Button>
                            </>
                          )}
                        </div>
                      </div>
                      
                      {tag.children?.length > 0 && (
                        <div className="u-margin-top-8 flex flex-col gap-xs u-margin-left-16 u-border-left-2px-solid-border-color u-padding-left-8">
                          {tag.children.map(sub => (
                            <div key={sub.id} className="flex justify-between items-center u-padding-4px-0">
                              {editingId === sub.id ? (
                                <div className="flex gap-sm items-center w-full">
                                  <input 
                                    type="text" 
                                    className="form-input u-flex-1 u-padding-4px" 
                                    value={editName} 
                                    onChange={e => setEditName(e.target.value)}
                                    onKeyDown={e => e.key === 'Enter' && handleRename(sub.id)}
                                  />
                                  <Button variant="primary" size="sm" onClick={() => handleRename(sub.id)}>💾</Button>
                                  <Button variant="secondary" size="sm" onClick={() => setEditingId(null)}>✕</Button>
                                </div>
                              ) : (
                                <>
                                  <span className="u-text-sm u-text-secondary">• {sub.name}</span>
                                  <div className="flex gap-xs items-center">
                                    <span className="u-text-xs u-text-secondary">{sub.itemCount} itens</span>
                                    <Button variant="secondary" size="sm" className="u-padding-4px-8px" onClick={() => { setEditingId(sub.id); setEditName(sub.name); }}>✏️</Button>
                                    <Button variant="danger" size="sm" className="u-padding-4px-8px" onClick={() => handleDelete(sub.id)}>✕</Button>
                                  </div>
                                </>
                              )}
                            </div>
                          ))}
                        </div>
                      )}
                    </div>
                  )}
                </div>
              ))}
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
