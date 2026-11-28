import { useConfirmDiscard } from '@/hooks/useConfirmDiscard';
import { NumberInput } from '@/components/common/NumberInput';
import { getErrorMessage } from '@/lib/errorUtils';
import { usePermissions } from '@/hooks/usePermissions';
import { PermissionButton } from '@/components/auth/PermissionButton';
import React, { useState, useEffect } from 'react';
import { MapPin, Loader2, Save, Navigation } from '@/components/ui/icons';
import {
  DialogGrid,
  DialogBody,
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogDescription,
  DialogFooter,
} from '@/components/ui/dialog';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Alert, AlertDescription } from '@/components/ui/alert';
import { useSeyalFeaturesCoreHRAddressesUpdateBranchAddressEndpoint } from '@/api/endpoints/core-hr/core-hr';
import { SeyalFeaturesCoreHRBranchesBranchResponse } from '@/api/models';
import { setConcurrencyToken } from '@/api/axios-client';

interface BranchAddressModalProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  branch: SeyalFeaturesCoreHRBranchesBranchResponse | null;
  onSuccess: () => void;
}

export const BranchAddressModal: React.FC<BranchAddressModalProps> = ({
  open,
  onOpenChange,
  branch,
  onSuccess,
}) => {
  const { check } = usePermissions();
  const [addressLine, setAddressLine] = useState('');
  const [city, setCity] = useState('');
  const [state, setState] = useState('');
  const [zip, setZip] = useState('');
  const [country, setCountry] = useState('');
  const [lat, setLat] = useState<string>('');
  const [long, setLong] = useState<string>('');
  const [error, setError] = useState<string | null>(null);

  const updateAddressMutation = useSeyalFeaturesCoreHRAddressesUpdateBranchAddressEndpoint();

  useEffect(() => {
    if (branch && branch.address) {
      setAddressLine(branch.address.addressLine || '');
      setCity(branch.address.city || '');
      setState(branch.address.state || '');
      setZip(branch.address.zip || '');
      setCountry(branch.address.country || '');
      setLat(
        branch.address.lat !== null && branch.address.lat !== undefined
          ? String(branch.address.lat)
          : '',
      );
      setLong(
        branch.address.long !== null && branch.address.long !== undefined
          ? String(branch.address.long)
          : '',
      );
    } else {
      setAddressLine('');
      setCity('');
      setState('');
      setZip('');
      setCountry('');
      setLat('');
      setLong('');
    }
    setError(null);
  }, [branch, open]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!check('organization.manage', { branchId: branch?.id }).allowed) return;
    if (!branch?.id) return;

    setError(null);
    try {
      const parsedLat = lat.trim() ? parseFloat(lat) : null;
      const parsedLong = long.trim() ? parseFloat(long) : null;

      if (parsedLat !== null && (isNaN(parsedLat) || parsedLat < -90 || parsedLat > 90)) {
        setError('Latitude must be a valid number between -90 and 90.');
        return;
      }
      if (parsedLong !== null && (isNaN(parsedLong) || parsedLong < -180 || parsedLong > 180)) {
        setError('Longitude must be a valid number between -180 and 180.');
        return;
      }

      if (branch.concurrencyToken) {
        setConcurrencyToken(branch.id, branch.concurrencyToken);
      }

      await updateAddressMutation.mutateAsync({
        id: branch.id,
        data: {
          addressLine: addressLine.trim() || undefined,
          city: city.trim() || undefined,
          state: state.trim() || undefined,
          zip: zip.trim() || undefined,
          country: country.trim() || undefined,
          lat: parsedLat,
          long: parsedLong,
        },
      });

      onSuccess();
      onOpenChange(false);
    } catch (err: unknown) {
      const msg = getErrorMessage(err, 'Failed to save branch address.');
      setError(msg);
    }
  };

  const handleGetCurrentLocation = () => {
    if ('geolocation' in navigator) {
      navigator.geolocation.getCurrentPosition(
        (position) => {
          setLat(position.coords.latitude.toFixed(6));
          setLong(position.coords.longitude.toFixed(6));
        },
        (err) => {
          setError(`Could not fetch geolocation: ${err.message}`);
        },
      );
    } else {
      setError('Geolocation is not supported by your browser.');
    }
  };

  const { handleOpenChange, requestClose, discardDialog } = useConfirmDiscard({
    isDirty:
      addressLine !== (branch?.address?.addressLine || '') ||
      city !== (branch?.address?.city || '') ||
      state !== (branch?.address?.state || '') ||
      zip !== (branch?.address?.zip || '') ||
      country !== (branch?.address?.country || '') ||
      lat !== String(branch?.address?.lat ?? '') ||
      long !== String(branch?.address?.long ?? ''),
    disabled: updateAddressMutation.isPending,
    onClose: () => onOpenChange(false),
    active: open,
  });
  return (
    <Dialog open={open} onOpenChange={handleOpenChange}>
      <DialogContent layout="two-column">
        <DialogHeader icon={<MapPin />}>
          <DialogTitle>Geographic & Postal Address</DialogTitle>
          <DialogDescription>
            Configure office location and GPS geofence coordinates for {branch?.name || 'branch'}.
          </DialogDescription>
        </DialogHeader>

        <form onSubmit={handleSubmit} className="dialog-form py-2">
          <DialogBody>
            {error && (
              <Alert variant="destructive">
                <AlertDescription>{error}</AlertDescription>
              </Alert>
            )}

            <div className="space-y-1.5">
              <Label htmlFor="branch-address-line" className="text-xs font-semibold">
                Street Address
              </Label>
              <Input
                id="branch-address-line"
                placeholder="e.g. 100 Broadway, Suite 400"
                value={addressLine}
                onChange={(e) => setAddressLine(e.target.value)}
                className="h-9 text-xs"
              />
            </div>

            <DialogGrid columns={2} className="gap-3">
              <div className="space-y-1.5">
                <Label htmlFor="branch-city" className="text-xs font-semibold">
                  City
                </Label>
                <Input
                  id="branch-city"
                  placeholder="New York"
                  value={city}
                  onChange={(e) => setCity(e.target.value)}
                  className="h-9 text-xs"
                />
              </div>
              <div className="space-y-1.5">
                <Label htmlFor="branch-state" className="text-xs font-semibold">
                  State / Province
                </Label>
                <Input
                  id="branch-state"
                  placeholder="NY"
                  value={state}
                  onChange={(e) => setState(e.target.value)}
                  className="h-9 text-xs"
                />
              </div>
            </DialogGrid>

            <DialogGrid columns={2} className="gap-3">
              <div className="space-y-1.5">
                <Label htmlFor="branch-zip" className="text-xs font-semibold">
                  Postal / Zip Code
                </Label>
                <Input
                  id="branch-zip"
                  placeholder="10005"
                  value={zip}
                  onChange={(e) => setZip(e.target.value)}
                  className="h-9 text-xs"
                />
              </div>
              <div className="space-y-1.5">
                <Label htmlFor="branch-country" className="text-xs font-semibold">
                  Country
                </Label>
                <Input
                  id="branch-country"
                  placeholder="United States"
                  value={country}
                  onChange={(e) => setCountry(e.target.value)}
                  className="h-9 text-xs"
                />
              </div>
            </DialogGrid>

            <div className="space-y-2.5 rounded-lg border border-border bg-muted/30 p-3">
              <div className="flex items-center justify-between">
                <Label className="flex items-center gap-1.5 text-xs font-semibold text-foreground">
                  <Navigation className="h-3.5 w-3.5 text-primary" />
                  <span>Geofencing Coordinates (Lat / Long)</span>
                </Label>
                <Button
                  type="button"
                  variant="ghost"
                  size="xs"
                  onClick={handleGetCurrentLocation}
                  className="h-6 cursor-pointer px-2 text-[11px] text-primary hover:text-primary"
                >
                  Use My Current Location
                </Button>
              </div>
              <DialogGrid columns={2} className="gap-3">
                <div>
                  <Label htmlFor="branch-lat" className="text-[11px] text-muted-foreground">
                    Latitude
                  </Label>
                  <NumberInput
                    id="branch-lat"
                    step="any"
                    placeholder="40.7128"
                    value={lat}
                    onChange={(e) => setLat(e.target.value)}
                    className="h-8 font-mono text-xs"
                  />
                </div>
                <div>
                  <Label htmlFor="branch-long" className="text-[11px] text-muted-foreground">
                    Longitude
                  </Label>
                  <NumberInput
                    id="branch-long"
                    step="any"
                    placeholder="-74.0060"
                    value={long}
                    onChange={(e) => setLong(e.target.value)}
                    className="h-8 font-mono text-xs"
                  />
                </div>
              </DialogGrid>
            </div>
          </DialogBody>

          <DialogFooter className="pt-2">
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={requestClose}
              className="cursor-pointer text-xs"
            >
              Cancel
            </Button>
            <PermissionButton
              permission="organization.manage"
              target={{ branchId: branch?.id }}
              type="submit"
              size="sm"
              disabled={updateAddressMutation.isPending}
              className="cursor-pointer gap-1.5 text-xs font-semibold"
            >
              {updateAddressMutation.isPending ? (
                <>
                  <Loader2 className="h-3.5 w-3.5 animate-spin" />
                  <span>Saving...</span>
                </>
              ) : (
                <>
                  <Save className="h-3.5 w-3.5" />
                  <span>Save Address</span>
                </>
              )}
            </PermissionButton>
          </DialogFooter>
        </form>
        {discardDialog}
      </DialogContent>
    </Dialog>
  );
};
