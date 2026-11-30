// Theme configuration - colors, typography, spacing

export const themeConfig = {
  colors: {
    // Primary Astrology Palette
    primary: {
      light: '#3D5B89',
      main: '#274472',
      dark: '#16213E',
    },
    secondary: {
      light: '#E88749',
      main: '#D96B27',
      dark: '#A94F17',
    },
    accent: {
      light: '#A9957F',
      main: '#8A7968',
      dark: '#665747',
    },
    // Neutral
    neutral: {
      white: '#FFFFFF',
      light: '#F2ECE1',
      lighter: '#FAF7F2',
      gray100: '#F5F1E9',
      gray200: '#E8E1D6',
      gray300: '#D5CCBF',
      gray400: '#A99F91',
      gray500: '#746F68',
      gray600: '#586477',
      gray700: '#274472',
      dark: '#16213E',
      darker: '#10182E',
    },
    // Status Colors
    success: '#48765C',
    warning: '#A94F17',
    error: '#A53B32',
    info: '#274472',
  },
  typography: {
    headingFontFamily: "Plus Jakarta Sans",
    fontFamily: "Plus Jakarta Sans",
    fontSize: {
      xs: '0.75rem',
      sm: '0.875rem',
      base: '1rem',
      lg: '1.125rem',
      xl: '1.25rem',
      '2xl': '1.5rem',
      '3xl': '1.875rem',
      '4xl': '2.25rem',
    },
    fontWeight: {
      light: 300,
      normal: 400,
      medium: 500,
      semibold: 600,
      bold: 700,
    },
  },
  spacing: {
    xs: '0.25rem',
    sm: '0.5rem',
    md: '1rem',
    lg: '1.5rem',
    xl: '2rem',
    '2xl': '3rem',
    '3xl': '4rem',
  },
  borderRadius: {
    none: '0',
    sm: '0.25rem',
    md: '0.5rem',
    lg: '1rem',
    xl: '1.5rem',
    full: '9999px',
  },
  shadows: {
    sm: '0 1px 2px 0 rgba(0, 0, 0, 0.05)',
    md: '0 4px 6px -1px rgba(0, 0, 0, 0.1)',
    lg: '0 10px 15px -3px rgba(0, 0, 0, 0.1)',
    xl: '0 20px 25px -5px rgba(0, 0, 0, 0.1)',
  },
  breakpoints: {
    xs: '460px',
    sm: '640px',
    md: '768px',
    lg: '1024px',
    xl: '1280px',
    '2xl': '1536px',
  },
};
