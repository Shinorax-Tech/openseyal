export interface LocationCoordinates {
  latitude: number;
  longitude: number;
  accuracy: number;
}

export interface LocationProvider {
  getCurrentPosition(options?: PositionOptions): Promise<LocationCoordinates>;
}

export const browserLocationProvider: LocationProvider = {
  getCurrentPosition: (options = { enableHighAccuracy: true, timeout: 10000, maximumAge: 0 }) =>
    new Promise((resolve, reject) => {
      if (typeof navigator === 'undefined' || !navigator.geolocation) {
        reject(new Error('Geolocation is not supported by this device.'));
        return;
      }

      navigator.geolocation.getCurrentPosition(
        ({ coords }) =>
          resolve({
            latitude: coords.latitude,
            longitude: coords.longitude,
            accuracy: coords.accuracy,
          }),
        (error) => {
          const message =
            error.code === error.PERMISSION_DENIED
              ? 'Location permission was denied. Allow location access in your device settings and try again.'
              : error.code === error.POSITION_UNAVAILABLE
                ? 'Your location is unavailable. Check that location services are enabled.'
                : 'Location lookup timed out. Please try again.';
          reject(new Error(message));
        },
        options,
      );
    }),
};
