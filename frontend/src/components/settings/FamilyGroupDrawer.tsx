import { useState } from 'react';
import { QRCodeSVG } from 'qrcode.react';
import { authApi } from '../../services/api';
import { getErrorMessage } from '../../utils/getErrorMessage';
import { useAuth } from '../../context/AuthContext';
import { useSnackbar } from '../../context/SnackbarContext';
import { User, Family } from '../../types';
import { Modal } from '../Modal';
import { Button } from '../ui';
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
  const { t } = useTranslation(['settings']);

  const [createFamilyLoading, setCreateFamilyLoading] = useState(false);
  const [joinFamilyLoading, setJoinFamilyLoading] = useState(false);
  const [showLeaveModal, setShowLeaveModal] = useState(false);
  const [leavingLoading, setLeavingLoading] = useState(false);

  const { register: registerCreate, handleSubmit: handleSubmitCreate, formState: { errors: errorsCreate }, setError: setErrorCreate } = useForm<CreateFamilyInputs>();
  const { register: registerJoin, handleSubmit: handleSubmitJoin, formState: { errors: errorsJoin }, setError: setErrorJoin } = useForm<JoinFamilyInputs>();

  if (!isOpen || !currentUser) return null;

  const familyDisplayCode = family?.familyCode || currentUser.familyId?.substring(0, 6).toUpperCase() || '';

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

  return (
    <>
      <div className="drawer-overlay" onClick={onClose}>
        <div className="drawer-content" onClick={(e) => e.stopPropagation()}>
          <div className="drawer-header">
            <h3>{t('family.title')}</h3>
            <button className="drawer-close" onClick={onClose}>✕</button>
          </div>

          {loading ? (
            <div className="skeleton u-w-full u-height-100" />
          ) : currentUser.familyId ? (
            <div className="flex flex-col gap-md u-mt-sm">
              <p><strong>{t('family.accessCode')}</strong></p>
              <div className="u-flex u-items-center u-gap-8px">
                <code className="u-font-bold u-text-accent u-w-full u-text-center u-font-size-1-4rem u-background-bg-secondary u-padding-6px-12px u-border-radius-border-radius-sm u-font-family-monospace">
                  {familyDisplayCode}
                </code>
              </div>
              <Button variant="secondary" className="u-w-full" onClick={async () => {
                try {
                  await navigator.clipboard.writeText(familyDisplayCode);
                  showSnackbar(t('family.copiedMsg'), 'success');
                } catch {
                  showSnackbar(t('family.copyErr'), 'error');
                }
              }}>
                {t('family.copyBtn')}
              </Button>

              <div className="u-flex u-items-center u-mt-md u-p-md u-flex-direction-column u-background-rgba-255-255-255-0-02 u-border-radius-border-radius-md u-border-1px-solid-rgba-255-255-255-0-05">
                <span className="u-text-sm u-mb-sm u-text-secondary">{t('family.scanQr')}</span>
                <div className="u-background-ffffff u-padding-12px u-border-radius-8px u-display-inline-block">
                  <QRCodeSVG value={familyDisplayCode} size={150} bgColor="#FFFFFF" fgColor="#000000" level="H" />
                </div>
              </div>

              <p className="u-text-secondary u-font-size-0-82rem u-line-height-1-4">
                {t('family.shareMsg')}
              </p>

              <Button variant="danger" className="u-mt-md u-w-full" onClick={() => setShowLeaveModal(true)}>
                {t('family.leaveBtn')}
              </Button>
            </div>
          ) : (
            <div className="flex flex-col gap-md u-mt-sm">
              <p className="u-text-base u-text-secondary">{t('family.noFamily')}</p>

              <form onSubmit={handleSubmitCreate(handleCreateFamily)} className="flex flex-col gap-xs border-top-light u-padding-top-16px">
                <label className="form-label">{t('family.createTitle')}</label>
                <div className="u-flex u-gap-8px">
                  <input type="text" placeholder={t('family.createPlaceholder')} {...registerCreate('familyName', { required: true })} className="u-flex-1 u-padding-8px" disabled={createFamilyLoading || joinFamilyLoading} />
                  <Button type="submit" variant="primary" disabled={createFamilyLoading || joinFamilyLoading}>{createFamilyLoading ? t('family.creatingBtn') : t('family.createBtn')}</Button>
                </div>
                {errorsCreate.familyName && <span className="u-text-accent u-font-size-0-72rem">{errorsCreate.familyName.message || 'Required'}</span>}
              </form>

              <form onSubmit={handleSubmitJoin(handleJoinFamily)} className="flex flex-col gap-xs border-top-light u-padding-top-16px">
                <label className="form-label">{t('family.joinTitle')}</label>
                <div className="u-flex u-gap-8px">
                  <input type="text" placeholder={t('family.joinPlaceholder')} {...registerJoin('familyCode', { required: true })} className="u-flex-1 u-padding-8px" disabled={createFamilyLoading || joinFamilyLoading} />
                  <Button type="submit" variant="primary" disabled={createFamilyLoading || joinFamilyLoading}>{joinFamilyLoading ? t('family.joiningBtn') : t('family.joinBtn')}</Button>
                </div>
                {errorsJoin.familyCode && <span className="u-text-accent u-font-size-0-72rem">{errorsJoin.familyCode.message || 'Required'}</span>}
              </form>
            </div>
          )}
        </div>
      </div>

      <Modal isOpen={showLeaveModal} onClose={() => setShowLeaveModal(false)} title={t('leaveModal.title')} maxWidth={400} center zIndex={9999}>
        <div className="u-text-center">
          {isOnlyFamilyAdmin && members.length > 1 && (
            <div className="u-mb-md u-background-rgba-245-158-11-0-1 u-border-1px-solid-rgba-245-158-11-0-4 u-border-radius-border-radius-md u-padding-10px-14px u-text-align-left">
              <p className="u-m-0 u-color-f59e0b u-font-size-0-82rem u-line-height-1p5">{t('leaveModal.adminWarn')}</p>
            </div>
          )}
          {isOnlyFamilyAdmin && members.length === 1 && (
            <div className="u-mb-md u-background-rgba-239-68-68-0-1 u-border-1px-solid-rgba-239-68-68-0-4 u-border-radius-border-radius-md u-padding-10px-14px u-text-align-left">
              <p className="u-m-0 u-color-danger u-font-size-0-82rem u-line-height-1p5">{t('leaveModal.deleteWarn')}</p>
            </div>
          )}
          <p className="u-text-secondary u-mb-lg u-text-base u-line-height-1-5">
            {t('leaveModal.desc')}
          </p>
          <div className="flex gap-md">
            <Button variant="secondary" className="u-flex-1" onClick={() => setShowLeaveModal(false)} disabled={leavingLoading}>{t('leaveModal.cancelBtn')}</Button>
            <Button variant="danger" className="u-flex-1" onClick={handleLeaveFamily} disabled={leavingLoading}>
              {leavingLoading ? t('leaveModal.leavingBtn') : t('leaveModal.confirmBtn')}
            </Button>
          </div>
        </div>
      </Modal>
    </>
  );
}
