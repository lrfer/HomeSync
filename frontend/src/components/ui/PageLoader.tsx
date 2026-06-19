import React from 'react';

export function PageLoader() {
  return (
    <div className="page-loader">
      <div className="page-loader-spinner" />
      <span className="page-loader-text">Carregando...</span>
    </div>
  );
}
