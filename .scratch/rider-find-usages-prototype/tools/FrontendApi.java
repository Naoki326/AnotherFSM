// PROTOTYPE metadata probe. Does not initialize IDE classes or start an IDE.
import java.lang.reflect.*;
public class FrontendApi {
  public static void main(String[] args) throws Exception {
    for (String name : args) {
      var type = Class.forName(name, false, FrontendApi.class.getClassLoader());
      System.out.println(type + " source=" + type.getProtectionDomain().getCodeSource().getLocation());
      for (var c : type.getDeclaredConstructors()) System.out.println("  " + c);
      for (var m : type.getDeclaredMethods()) System.out.println("  " + m);
      for (var f : type.getDeclaredFields()) System.out.println("  " + f);
    }
  }
}
