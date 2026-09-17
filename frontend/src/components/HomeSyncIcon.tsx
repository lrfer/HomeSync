import { useId } from 'react';

interface Props {
  size?: number;
  /**
   * Pinta a marca em cor sólida em vez do gradiente. Use `"currentColor"` para
   * herdar a cor do texto ao redor — é o que mantém a marca legível sobre
   * superfícies onde o gradiente violeta→ciano não contrasta.
   */
  color?: string;
  /**
   * Rótulo acessível. Sem ele o SVG é marcado como decorativo, que é o certo
   * quando o nome "HomeSync" já aparece escrito ao lado.
   */
  title?: string;
}

/**
 * Marca HomeSync.
 *
 * Duas peças em rotação de 180° uma da outra: o braço de cada uma entra no
 * vazado da haste oposta e para duas unidades antes da parede do outro lado —
 * elas se encaixam sem nunca se tocar. O "sync" está na construção da letra,
 * não num símbolo pendurado nela.
 *
 * A geometria vive numa grade de 40x41 e está centrada com folga numa caixa
 * 44x44, para o símbolo ficar quadrado onde é usado (header, cartões de auth,
 * ícone de app) sem distorcer.
 */
export default function HomeSyncIcon({ size = 32, color, title }: Props) {
  // O id do gradiente precisa ser único por instância: duas cópias na mesma
  // página com o mesmo id fariam a segunda referenciar o gradiente da primeira.
  const gradientId = useId();
  const fill = color ?? `url(#${gradientId})`;

  return (
    <svg
      width={size}
      height={size}
      viewBox="0 0 44 44"
      xmlns="http://www.w3.org/2000/svg"
      role={title ? 'img' : undefined}
      aria-label={title}
      aria-hidden={title ? undefined : true}
      focusable="false"
    >
      {title ? <title>{title}</title> : null}
      {color ? null : (
        <defs>
          {/*
            userSpaceOnUse é obrigatório aqui: no modo padrão (objectBoundingBox)
            cada retângulo receberia seu próprio gradiente, e as hastes verticais
            — de bbox estreita — sairiam chapadas.
          */}
          <linearGradient id={gradientId} gradientUnits="userSpaceOnUse" x1="2" y1="1.5" x2="42" y2="42.5">
            <stop offset="0" stopColor="#8b5cf6" />
            <stop offset="1" stopColor="#06b6d4" />
          </linearGradient>
        </defs>
      )}

      <g fill={fill} transform="translate(2 1.5)">
        {/* peça 1 — haste esquerda + braço superior */}
        <rect x="0" y="0" width="16" height="5" />
        <rect x="0" y="36" width="16" height="5" />
        <rect x="0" y="0" width="5" height="41" />
        <rect x="11" y="0" width="5" height="22" />
        <rect x="11" y="30" width="5" height="11" />
        <rect x="11" y="13" width="22" height="5" />

        {/* peça 2 — rotação de 180° da peça 1 em torno de (20, 20.5) */}
        <rect x="24" y="36" width="16" height="5" />
        <rect x="24" y="0" width="16" height="5" />
        <rect x="35" y="0" width="5" height="41" />
        <rect x="24" y="19" width="5" height="22" />
        <rect x="24" y="0" width="5" height="11" />
        <rect x="7" y="23" width="22" height="5" />
      </g>
    </svg>
  );
}
