import { User, Family, FamilyAuditLog } from '../../types';
import { FamilyGroupDrawer } from './FamilyGroupDrawer';
import { MembersDrawer } from './MembersDrawer';

interface FamilySettingsSectionProps {
  activeFamilyDrawer: boolean;
  activeMembersDrawer: boolean;
  onClose: () => void;
  family: Family | null;
  members: User[];
  familyLogs: FamilyAuditLog[];
  loading: boolean;
  isOnlyFamilyAdmin: boolean;
  onFamilyChanged: () => void;
  onUpdateMemberRole: (memberId: string, role: string, allowedTabs: string[]) => void;
  onRemoveFromFamily: (memberId: string) => void;
}

export function FamilySettingsSection({
  activeFamilyDrawer, activeMembersDrawer, onClose,
  family, members, familyLogs, loading, isOnlyFamilyAdmin,
  onFamilyChanged, onUpdateMemberRole, onRemoveFromFamily
}: FamilySettingsSectionProps) {
  return (
    <>
      <FamilyGroupDrawer
        isOpen={activeFamilyDrawer}
        onClose={onClose}
        family={family}
        members={members}
        loading={loading}
        isOnlyFamilyAdmin={isOnlyFamilyAdmin}
        onFamilyChanged={onFamilyChanged}
      />
      <MembersDrawer
        isOpen={activeMembersDrawer}
        onClose={onClose}
        members={members}
        familyLogs={familyLogs}
        loading={loading}
        onUpdateMemberRole={onUpdateMemberRole}
        onRemoveFromFamily={onRemoveFromFamily}
      />
    </>
  );
}
