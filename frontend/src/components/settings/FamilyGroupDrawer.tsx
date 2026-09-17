import { useState } from 'react';
import { QRCodeSVG } from 'qrcode.react';
import { authApi } from '../../services/api';
import { getErrorMessage } from '../../utils/getErrorMessage';
import { useAuth } from '../../context/AuthContext';
import { useSnackbar } from '../../context/SnackbarContext';
import { User, Family } from '../../types';
import { Button, Dialog, FormField } from '../ui';
import { useTranslation } from 'react-i18next';
import { useForm } from 'react-hook-form';

interface FamilyGroupDrawerProps {
  isOpen: boolean;
  onClose: () => void;
  family: Family | null;
  members: User[];
  loading: boolean;
  isOnlyFamilyAdmin: boolean;
  onFamilyChanged: () => void;
}

type CreateFamilyInputs = {
  familyName: string;
};

type JoinFamilyInputs = {
  familyCode: string;
};

export function FamilyGroupDrawer({
  isOpen,
  onClose,
  family,
  members,
  loading,
  isOnlyFamilyAdmin,
  onFamilyChanged,
}: FamilyGroupDrawerProps) {
  const { showSnackbar } = useSnackbar();
  const { currentUser, setCurrentUser, setActiveProfile } = useAuth();
  const { t } = useTranslation(['settings', 'common']);

  const [createFamilyLoading, setCreateFamilyLoading] = useState(false);
  const [joinFamilyLoading, setJoinFamilyLoading] = useState(false);
  const [showLeaveModal, setShowLeaveModal] = useState(false);
  const [leavingLoading, setLeavingLoading] = useState(false);

  const { register: registerCreate, handleSubmit: handleSubmitCreate, formState: { errors: errorsCreate }, setError: setErrorCreate } = useForm<CreateFamilyInputs>();
  const { register: registerJoin, handleSubmit: handleSubmitJoin, formState: { errors: errorsJoin }, setError: setErrorJoin } = useForm<JoinFamilyInputs>();

  if (!currentUser) return null;

  const familyDisplayCode = family?.familyCode || currentUser.familyId?.substring(0, 6).toUpperCase() || '';
  const busy = createFamilyLoading || joinFamilyLoading;

  async function handleCreateFamily(data: CreateFamilyInputs) {
    if (!data.familyName.trim() || createFamilyLoading) return;
    setCreateFamilyLoading(true);
    try {
      const newFamily = await authApi.createFamily(data.familyName.trim());
      const updatedUser: User = { ...currentUser!, familyId: newFamily.id, role: 'FamilyAdmin' };
      setCurrentUser(updatedUser);
      localStorage.setItem('currentUser', JSON.stringify(updatedUser));
      setActiveProfile(newFamily.id || null);
      showSnackbar(t('family.createSuccess', { code: newFamily.familyCode }), 'success');
      onClose();
      onFamilyChanged();
    } catch (err: any) {
      if (err.errors) {
        Object.keys(err.errors).forEach(key => {
          const fieldName = key.charAt(0).toLowerCase() + key.slice(1);
          setErrorCreate(fieldName as keyof CreateFamilyInputs, { type: 'server', message: err.errors[key][0] });
        });
      } else {
        showSnackbar(t('family.createErr') + getErrorMessage(err), 'error');
      }
    } finally {
      setCreateFamilyLoading(false);
    }
  }

  async function handleJoinFamily(data: JoinFamilyInputs) {
    if (!data.familyCode.trim() || joinFamilyLoading) return;
    setJoinFamilyLoading(true);
    try {
      const updatedUser = await authApi.joinFamily(data.familyCode.trim().toUpperCase());
      setCurrentUser(updatedUser);
      localStorage.setItem('currentUser', JSON.stringify(updatedUser));
      setActiveProfile(updatedUser.familyId || null);
      showSnackbar(t('family.joinSuccess'), 'success');
      onClose();
      onFamilyChanged();
    } catch (err: any) {
      if (err.errors) {
        Object.keys(err.errors).forEach(key => {
          const fieldName = key.charAt(0).toLowerCase() + key.slice(1);
          setErrorJoin(fieldName as keyof JoinFamilyInputs, { type: 'server', message: err.errors[key][0] });
        });
      } else {
        showSnackbar(t('family.joinErr') + getErrorMessage(err), 'error');
      }
    } finally {
      setJoinFamilyLoading(false);
    }
  }

  async function handleLeaveFamily() {
    setLeavingLoading(true);
    try {
      const updatedUser = await authApi.leaveFamily();
      setCurrentUser(updatedUser);
      setActiveProfile(updatedUser.id || null);
      showSnackbar(t('family.leaveSuccess'), 'success');
      setShowLeaveModal(false);
      onClose();
      onFamilyChanged();
    } catch (err: unknown) {
      showSnackbar(t('family.leaveErr') + getErrorMessage(err), 'error');
    } finally {
      setLeavingLoading(false);
    }
  }

  async function copyCode() {
    try {
      await navigator.clipboard.writeText(familyDisplayCode);
      showSnackbar(t('family.copiedMsg'), 'success');
    } catch {
      showSnackbar(t('family.copyErr'), 'error');
    }
  }

  const required = t('common:validation.required');

  return (
    <>
      <Dialog open={isOpen} onClose={onClose} title={t('family.title')} variant="drawer" closeLabel={t('common:action.close')}>
        {loading ? (
          <div className="skeleton w-full" style={{ height: 100 }} />
        ) : currentUser.familyId ? (
          <div className="stack stack--md">
            <FormField label={t('family.accessCode')}>
              <code className="family-code">{familyDisplayCode}</code>
            </FormField>
            <Button variant="secondary" className="w-full" onClick={copyCode}>
              {t('family.copyBtn')}
            </Button>

            <div className="notice text-center stack stack--xs" style={{ alignItems: 'center' }}>
              <span className="text-sm text-secondary">{t('family.scanQr')}</span>
              <div className="qr-box">
                <QRCodeSVG value={familyDisplayCode} size={150} bgColor="#FFFFFF" fgColor="#000000" level="H" />
              </div>
            </div>

            <p className="text-secondary text-sm m-0">{t('family.shareMsg')}</p>

            <Button variant="danger" className="w-full" onClick={() => setShowLeaveModal(true)}>
              {t('family.leaveBtn')}
            </Button>
          </div>
        ) : (
          <div className="stack stack--lg">
            <p className="text-base text-secondary m-0">{t('family.noFamily')}</p>

            <form onSubmit={handleSubmitCreate(handleCreateFamily)} noValidate>
              <FormField label={t('family.createTitle')} error={errorsCreate.familyName ? (errorsCreate.familyName.message || required) : undefined}>
                <div className="input-group">
                  <input type="text" placeholder={t('family.createPlaceholder')} {...registerCreate('familyName', { required: true })} className="input-group-grow" disabled={busy} />
                  <Button type="submit" variant="primary" disabled={busy}>{createFamilyLoading ? t('family.creatingBtn') : t('family.createBtn')}</Button>
                </div>
              </FormField>
            </form>

            <form onSubmit={handleSubmitJoin(handleJoinFamily)} noValidate>
              <FormField label={t('family.joinTitle')} error={errorsJoin.familyCode ? (errorsJoin.familyCode.message || required) : undefined}>
                <div className="input-group">
                  <input type="text" placeholder={t('family.joinPlaceholder')} {...registerJoin('familyCode', { required: true })} className="input-group-grow" disabled={busy} style={{ textTransform: 'uppercase' }} />
                  <Button type="submit" variant="primary" disabled={busy}>{joinFamilyLoading ? t('family.joiningBtn') : t('family.joinBtn')}</Button>
                </div>
              </FormField>
            </form>
          </div>
        )}
      </Dialog>

      <Dialog
        open={showLeaveModal}
        onClose={() => setShowLeaveModal(false)}
        title={t('leaveModal.title')}
        variant="center"
        disableDismiss={leavingLoading}
        footer={
          <div className="action-row">
            <Button variant="secondary" onClick={() => setShowLeaveModal(false)} disabled={leavingLoading}>{t('leaveModal.cancelBtn')}</Button>
            <Button variant="danger" onClick={handleLeaveFamily} disabled={leavingLoading}>
              {leavingLoading ? t('leaveModal.leavingBtn') : t('leaveModal.confirmBtn')}
            </Button>
          </div>
        }
      >
        <div className="stack stack--md">
          {isOnlyFamilyAdmin && members.length > 1 && (
            <div className="notice notice--warning">{t('leaveModal.adminWarn')}</div>
          )}
          {isOnlyFamilyAdmin && members.length === 1 && (
            <div className="notice notice--danger">{t('leaveModal.deleteWarn')}</div>
          )}
          <p className="text-secondary text-base m-0">{t('leaveModal.desc')}</p>
        </div>
      </Dialog>
    </>
  );
}
