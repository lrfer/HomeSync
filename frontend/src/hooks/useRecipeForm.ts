import { useState, useEffect } from 'react';
import { useNavigate } from 'react-router-dom';
import { recipesApi, pantryApi } from '../services/api';
import { Recipe, PantryItem } from '../types';
import { calcRecipeMacros } from '../utils/macroCalculator';

export interface RecipeMacros {
  calories: number;
  carbs: number;
  proteins: number;
  fats: number;
}

const DEFAULT_TAGS = ['Proteico', 'Sem Glúten', 'Low Carb', 'Vegano', 'Vegetariano', 'Rápido', 'Fácil', 'Fit', 'Sobremesa'];

export function useRecipeForm(id: string | undefined, profileId: string | null) {
  const navigate = useNavigate();
  const isEdit = !!id;

  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [prepTime, setPrepTime] = useState<number>(30);
  const [servings, setServings] = useState<number>(2);
  const [category, setCategory] = useState('Almoço');
  const [imageUrl, setImageUrl] = useState('');
  const [tagsInput, setTagsInput] = useState('');
  const [ingredients, setIngredients] = useState<any[]>([]);
  const [steps, setSteps] = useState<string[]>(['']);
  const [stepTimers, setStepTimers] = useState<(number | null)[]>([null]);
  const [recipeMacros, setRecipeMacros] = useState<RecipeMacros>({ calories: 0, carbs: 0, proteins: 0, fats: 0 });
  const [pantryItems, setPantryItems] = useState<PantryItem[]>([]);
  const [existingTags, setExistingTags] = useState<string[]>([]);

  useEffect(() => {
    // Guarda de corrida: se `id` mudar (ou o form desmontar) com fetch em voo, a resposta antiga
    // não pode resolver depois e sobrescrever o formulário com dados da receita anterior.
    let alive = true;
    pantryApi.getAll()
      .then(data => { if (alive) setPantryItems(data || []); })
      .catch(console.error);

    recipesApi.getAll().then(all => {
      if (!alive) return;
      const tagsSet = new Set<string>(DEFAULT_TAGS);
      all.forEach(r => r.tags?.forEach(t => t && tagsSet.add(t)));
      setExistingTags(Array.from(tagsSet));
    }).catch(console.error);

    if (!id) return () => { alive = false; };
    recipesApi.getById(id).then(r => {
      if (!alive) return;
      setTitle(r.title || '');
      setDescription(r.description || '');
      setPrepTime(r.prepTime || 30);
      setServings(r.servings || 2);
      setCategory(r.category || 'Almoço');
      setImageUrl(r.imageUrl || '');
      setTagsInput(r.tags?.join(', ') || '');
      setIngredients(r.ingredients || []);
      setSteps(r.steps?.length ? r.steps : ['']);
      setStepTimers(
        r.stepTimers?.length ? r.stepTimers
        : r.steps?.length ? new Array(r.steps.length).fill(null)
        : [null]
      );
      setRecipeMacros(r.macros ? {
        calories: r.macros.calories || 0,
        carbs: r.macros.carbs || 0,
        proteins: r.macros.proteins || 0,
        fats: r.macros.fats || 0,
      } : { calories: 0, carbs: 0, proteins: 0, fats: 0 });
    }).catch(console.error);
    return () => { alive = false; };
  }, [id]);

  function recalcMacros() {
    const calc = calcRecipeMacros(ingredients, servings || 1, servings || 1, pantryItems);
    setRecipeMacros({
      calories: calc.calories,
      carbs: calc.carbs,
      proteins: calc.protein,
      fats: calc.fat,
    });
    return calc;
  }

  async function saveRecipe(overrides?: any): Promise<void> {
    const payload: Recipe = {
      title: overrides?.title ?? title,
      description: overrides?.description ?? description,
      prepTime: overrides?.prepTime ?? (prepTime || 0),
      servings: overrides?.servings ?? (servings || 1),
      ingredients: overrides?.ingredients ?? ingredients,
      steps: (overrides?.steps ?? steps).map((s: string) => s.trim()).filter(Boolean),
      imageUrl: overrides?.imageUrl ?? imageUrl,
      tags: overrides?.tagsInput ? overrides.tagsInput.split(',').map((t: string) => t.trim()).filter(Boolean) : (tagsInput ? tagsInput.split(',').map(t => t.trim()).filter(Boolean) : []),
      macros: overrides?.recipeMacros ? {
        calories: overrides.recipeMacros.calories,
        carbs: overrides.recipeMacros.carbs,
        fats: overrides.recipeMacros.fats ?? overrides.recipeMacros.fat,
        proteins: overrides.recipeMacros.proteins ?? overrides.recipeMacros.protein,
      } : {
        calories: recipeMacros.calories,
        carbs: recipeMacros.carbs,
        fats: recipeMacros.fats,
        proteins: recipeMacros.proteins,
      },
      profileId: profileId || undefined,
      category: overrides?.category ?? category,
      stepTimers: overrides?.stepTimers ?? stepTimers,
    };

    if (isEdit && id) {
      await recipesApi.update(id, payload);
    } else {
      await recipesApi.create(payload);
    }
    navigate('/');
  }

  return {
    isEdit,
    title, setTitle,
    description, setDescription,
    prepTime, setPrepTime,
    servings, setServings,
    category, setCategory,
    imageUrl, setImageUrl,
    tagsInput, setTagsInput,
    ingredients, setIngredients,
    steps, setSteps,
    stepTimers, setStepTimers,
    recipeMacros, setRecipeMacros,
    pantryItems,
    existingTags,
    recalcMacros,
    saveRecipe,
    navigate,
  };
}
