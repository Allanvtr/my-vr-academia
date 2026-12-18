import { Dimensions } from 'react-native';

const { width } = Dimensions.get('window');

const baseWidth = 375;
// Largura máxima usada na escala. Em celulares (abaixo disso) nada muda;
// em tablets a interface fica no tamanho de um celular grande.
const maxWidth = 480;

export const responsiveSize = (size: number) => {
  return (Math.min(width, maxWidth) / baseWidth) * size;
};
