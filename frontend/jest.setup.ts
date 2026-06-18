import '@testing-library/jest-dom';

const localStorageMock = {
  getItem: jest.fn(() => null),
  setItem: jest.fn(),
  removeItem: jest.fn(),
  clear: jest.fn(),
};

Object.defineProperty(global, 'localStorage', {
  value: localStorageMock,
  writable: true,
});

global.fetch = jest.fn();

beforeEach(() => {
  jest.clearAllMocks();
  (global.localStorage.getItem as jest.Mock).mockReturnValue(null);
});
