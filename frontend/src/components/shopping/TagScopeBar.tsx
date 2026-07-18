import { memo } from 'react';
import { Tag } from '../../types';
import { Chip } from '../ui';
import { useTranslation } from 'react-i18next';

interface TagScopeBarProps {
  tags: Tag[];
  scopeTagId: string | null;
  /** Principal do escopo atual — fica marcada mesmo quando quem está selecionado é uma subtag. */
  rootIdOfScope: string | null;
  subtags: Tag[];
  onSelect: (tagId: string | null) => void;
}

/**
 * Menu de tags em NO MÁXIMO 2 linhas (Fase 5.2): a 1ª lista as principais; a 2ª só aparece
 * quando a principal selecionada tem subtags. Nunca há uma 3ª linha porque a árvore tem 2 níveis.
 */
export const TagScopeBar = memo(function TagScopeBar({
  tags, scopeTagId, rootIdOfScope, subtags, onSelect,
}: TagScopeBarProps) {
  const { t } = useTranslation('shopping');

  return (
    <div className="flex flex-col gap-xs u-mb-md">
      <div className="flex gap-xs u-overflow-x-auto u-padding-bottom-4 u-max-width-100 u-scrollbar-width-none">
        <Chip variant="filter" selected={!scopeTagId} onClick={() => onSelect(null)}>
          {t('checklist.filterAll')}
        </Chip>
        {tags.map(tag => (
          <Chip
            key={tag.id}
            variant="filter"
            selected={rootIdOfScope === tag.id}
            onClick={() => onSelect(tag.id)}
          >
            {tag.name}{tag.itemCount > 0 ? ` ${tag.itemCount}` : ''}
          </Chip>
        ))}
      </div>

      {subtags.length > 0 && (
        <div className="flex gap-xs u-overflow-x-auto u-padding-bottom-4 u-max-width-100 u-scrollbar-width-none">
          {/* Voltar para o ramo inteiro da principal selecionada. */}
          <Chip
            variant="filter"
            selected={scopeTagId === rootIdOfScope}
            onClick={() => onSelect(rootIdOfScope)}
          >
            {t('scope.wholeBranch')}
          </Chip>
          {subtags.map(sub => (
            <Chip
              key={sub.id}
              variant="filter"
              selected={scopeTagId === sub.id}
              onClick={() => onSelect(sub.id)}
            >
              {sub.name}{sub.itemCount > 0 ? ` ${sub.itemCount}` : ''}
            </Chip>
          ))}
        </div>
      )}
    </div>
  );
});
