import React from 'react';
import type { User } from '../types';
import { UserForm } from './UserForm';

interface EditUserModalProps {
  user: User;
  onUserChange: (user: User) => void;
  onSubmit: (e: React.FormEvent) => void;
  onClose: () => void;
}

export function EditUserModal({ user, onUserChange, onSubmit, onClose }: EditUserModalProps) {
  return (
    <div className="modal-overlay">
      <div className="modal-content">
        <div className="modal-header">
          <h3 className="modal-title">Editar Permissões & Cargos</h3>
          <button className="btn-close-modal" onClick={onClose}>✕</button>
        </div>
        <UserForm 
          user={user} 
          onUserChange={onUserChange} 
          onSubmit={onSubmit} 
          onCancel={onClose} 
        />
      </div>
    </div>
  );
}
